#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <msiquery.h>
#include <shlobj.h>
#include <wchar.h>

static const WCHAR start_key[] = L"Software\\Microsoft\\Windows\\CurrentVersion\\Run";
static const WCHAR menu_key[] = L"Software\\Classes\\DesktopBackground\\Shell";
static const WCHAR group_name[] = L"DeskKit.DesktopMenu";
static const WCHAR identity_key[] = L"Software\\DeskKit\\DesktopMenuIdentity";
static const WCHAR verb_prefix[] = L" --desktop-menu-action ";
static const REGSAM change_access = KEY_READ | KEY_WRITE | DELETE;

static BOOL Missing(LSTATUS status)
{
    return status == ERROR_FILE_NOT_FOUND || status == ERROR_PATH_NOT_FOUND;
}

static BOOL IsVerb(const WCHAR *name)
{
    if (*name == L'\0') return FALSE;
    while (*name != L'\0') {
        if ((*name < L'a' || *name > L'z') && *name != L'-') return FALSE;
        ++name;
    }
    return TRUE;
}

static LSTATUS ReadOwnedCommand(HKEY key, const WCHAR *subkey, const WCHAR *name, const WCHAR *app,
                                BOOL is_verb, BOOL *owned)
{
    WCHAR command[32768];
    DWORD bytes = sizeof(command);
    LSTATUS status = RegGetValueW(key, subkey, name, RRF_RT_REG_SZ | RRF_NOEXPAND, NULL, command, &bytes);
    *owned = FALSE;
    if (Missing(status) || status == ERROR_UNSUPPORTED_TYPE || status == ERROR_MORE_DATA) return ERROR_SUCCESS;
    if (status != ERROR_SUCCESS) return status;

    size_t length = wcslen(app);
    if (wcslen(command) < length + 2 || command[0] != L'"' || command[length + 1] != L'"' ||
        CompareStringOrdinal(command + 1, (int)length, app, (int)length, TRUE) != CSTR_EQUAL)
        return ERROR_SUCCESS;

    const WCHAR *tail = command + length + 2;
    if (!is_verb) {
        *owned = *tail == L'\0';
    } else {
        size_t prefix_length = ARRAYSIZE(verb_prefix) - 1;
        *owned = wcsncmp(tail, verb_prefix, prefix_length) == 0 && IsVerb(tail + prefix_length);
    }
    return ERROR_SUCCESS;
}

static LSTATUS RemoveStartup(HKEY user, const WCHAR *app)
{
    HKEY key;
    LSTATUS status = RegOpenKeyExW(user, start_key, 0, KEY_QUERY_VALUE | KEY_SET_VALUE, &key);
    if (Missing(status)) return ERROR_SUCCESS;
    if (status != ERROR_SUCCESS) return status;

    BOOL owned;
    status = ReadOwnedCommand(key, NULL, L"DeskKit", app, FALSE, &owned);
    if (status == ERROR_SUCCESS && owned)
        status = RegDeleteValueW(key, L"DeskKit");
    RegCloseKey(key);
    return Missing(status) ? ERROR_SUCCESS : status;
}

static LSTATUS RemoveDesktopMenu(HKEY user, const WCHAR *app)
{
    HKEY shell = NULL, group = NULL, verbs = NULL;
    BOOL changed = FALSE;
    DWORD marker = 0, marker_bytes = sizeof(marker), count = 0;
    LSTATUS status = RegOpenKeyExW(user, menu_key, 0, change_access, &shell);
    if (status != ERROR_SUCCESS) goto done;
    status = RegOpenKeyExW(shell, group_name, 0, KEY_READ, &group);
    if (status != ERROR_SUCCESS) goto done;
    status = RegGetValueW(group, NULL, L"DeskKitRegistration", RRF_RT_REG_DWORD, NULL, &marker, &marker_bytes);
    if (status == ERROR_UNSUPPORTED_TYPE) { status = ERROR_SUCCESS; goto done; }
    if (status != ERROR_SUCCESS || marker != 1) goto done;
    status = RegOpenKeyExW(group, L"ExtendedSubCommandsKey\\Shell", 0, change_access, &verbs);
    if (status != ERROR_SUCCESS) goto done;
    status = RegQueryInfoKeyW(verbs, NULL, NULL, NULL, &count, NULL, NULL, NULL, NULL, NULL, NULL, NULL);
    if (status != ERROR_SUCCESS) goto done;

    // Walk backwards so deleting one item keeps the remaining indices stable.
    while (count > 0) {
        WCHAR item_name[256];
        DWORD item_length = ARRAYSIZE(item_name);
        HKEY item;
        BOOL owned;
        status = RegEnumKeyExW(verbs, --count, item_name, &item_length, NULL, NULL, NULL, NULL);
        if (status == ERROR_NO_MORE_ITEMS) continue;
        if (status != ERROR_SUCCESS) goto done;
        status = RegOpenKeyExW(verbs, item_name, 0, KEY_READ, &item);
        if (Missing(status)) continue;
        if (status != ERROR_SUCCESS) goto done;
        status = ReadOwnedCommand(item, L"command", NULL, app, TRUE, &owned);
        RegCloseKey(item);
        if (status != ERROR_SUCCESS) goto done;
        if (owned) {
            status = RegDeleteTreeW(verbs, item_name);
            if (status != ERROR_SUCCESS && !Missing(status)) goto done;
            changed = TRUE;
        }
    }

    status = RegQueryInfoKeyW(verbs, NULL, NULL, NULL, &count, NULL, NULL, NULL, NULL, NULL, NULL, NULL);
    if (status == ERROR_SUCCESS && changed && count == 0)
        status = RegDeleteTreeW(shell, group_name);

done:
    if (verbs) RegCloseKey(verbs);
    if (group) RegCloseKey(group);
    if (shell) RegCloseKey(shell);
    if (changed) SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, NULL, NULL);
    return Missing(status) ? ERROR_SUCCESS : status;
}


static BOOL IsPackageName(const WCHAR *name)
{
    const WCHAR prefix[] = L"DeskKit.PrimaryMenu_";
    if (wcsncmp(name, prefix, ARRAYSIZE(prefix) - 1) != 0) return FALSE;
    for (; *name; ++name) {
        if ((*name < L'a' || *name > L'z') && (*name < L'A' || *name > L'Z') &&
            (*name < L'0' || *name > L'9') && *name != L'.' && *name != L'_' && *name != L'-')
            return FALSE;
    }
    return TRUE;
}

static LSTATUS RemoveIdentity(HKEY user, const WCHAR *app)
{
    HKEY marker;
    LSTATUS status = RegOpenKeyExW(user, identity_key, 0, change_access, &marker);
    if (Missing(status)) return ERROR_SUCCESS;
    if (status != ERROR_SUCCESS) return status;
    BOOL cleared = FALSE;
    WCHAR app_path[32768];
    DWORD size = sizeof(app_path);
    status = RegGetValueW(marker, NULL, L"AppPath", RRF_RT_REG_SZ, NULL, app_path, &size);
    if (Missing(status)) {
        DWORD subkeys = 0, values = 0;
        if (RegQueryInfoKeyW(marker, NULL, NULL, NULL, &subkeys, NULL, NULL,
            &values, NULL, NULL, NULL, NULL) == ERROR_SUCCESS)
            cleared = subkeys == 0 && values == 0;
    }
    if (status == ERROR_SUCCESS && CompareStringOrdinal(app, -1, app_path, -1, TRUE) == CSTR_EQUAL) {
        WCHAR package[256];
        size = sizeof(package);
        status = RegGetValueW(marker, NULL, L"PackageFullName", RRF_RT_REG_SZ, NULL, package, &size);
        if (status == ERROR_SUCCESS && IsPackageName(package)) {
            WCHAR command[1024], powershell[MAX_PATH];
            UINT length = GetSystemDirectoryW(powershell, ARRAYSIZE(powershell));
            if (!length || length >= ARRAYSIZE(powershell) - 50) {
                status = ERROR_INVALID_DATA;
                goto done;
            }
            wcscat_s(powershell, ARRAYSIZE(powershell), L"\\WindowsPowerShell\\v1.0\\powershell.exe");
            if (swprintf_s(command, ARRAYSIZE(command),
                L"\"%ls\" -NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; "
                L"Get-AppxPackage -Name DeskKit.PrimaryMenu | Where-Object PackageFullName -eq '%ls' | Remove-AppxPackage; "
                L"if (Get-AppxPackage -Name DeskKit.PrimaryMenu | Where-Object PackageFullName -eq '%ls') { exit 1 }\"",
                powershell, package, package) < 0) {
                status = ERROR_INVALID_DATA;
                goto done;
            }

            STARTUPINFOW startup = { 0 };
            startup.cb = sizeof(startup);
            PROCESS_INFORMATION process = { 0 };
            if (!CreateProcessW(powershell, command, NULL, NULL, FALSE, CREATE_NO_WINDOW, NULL, NULL, &startup, &process)) {
                status = GetLastError();
                goto done;
            }
            DWORD wait = WaitForSingleObject(process.hProcess, 120000);
            DWORD exit_code = 1;
            if (wait == WAIT_OBJECT_0) GetExitCodeProcess(process.hProcess, &exit_code);
            else if (wait == WAIT_TIMEOUT) TerminateProcess(process.hProcess, 1);
            CloseHandle(process.hThread);
            CloseHandle(process.hProcess);
            if (wait == WAIT_OBJECT_0 && exit_code == 0) {
                LSTATUS package_status = RegDeleteValueW(marker, L"PackageFullName");
                status = RegDeleteValueW(marker, L"AppPath");
                if (status == ERROR_SUCCESS && package_status == ERROR_SUCCESS) {
                    DWORD subkeys = 0, values = 0;
                    if (RegQueryInfoKeyW(marker, NULL, NULL, NULL, &subkeys, NULL, NULL,
                        &values, NULL, NULL, NULL, NULL) == ERROR_SUCCESS)
                        cleared = subkeys == 0 && values == 0;
                }
            } else status = wait == WAIT_TIMEOUT ? ERROR_TIMEOUT : ERROR_INSTALL_FAILURE;
        }
    }
done:
    RegCloseKey(marker);
    if (cleared) status = RegDeleteKeyW(user, identity_key);
    return Missing(status) ? ERROR_SUCCESS : status;
}

__declspec(dllexport) UINT __stdcall RemoveOwnedShellRegistration(MSIHANDLE install)
{
    if (!MsiGetMode(install, MSIRUNMODE_COMMIT)) return ERROR_SUCCESS;

    WCHAR app[32768];
    DWORD characters = ARRAYSIZE(app);
    UINT result = MsiGetPropertyW(install, L"CustomActionData", app, &characters);
    if (result != ERROR_SUCCESS) return result;
    if (characters == 0) return ERROR_BAD_ARGUMENTS;

    HKEY user;
    LSTATUS user_status = RegOpenCurrentUser(KEY_READ, &user);
    if (user_status != ERROR_SUCCESS) return (UINT)user_status;
    LSTATUS startup_status = RemoveStartup(user, app);
    LSTATUS menu_status = RemoveDesktopMenu(user, app);
    LSTATUS identity_status = RemoveIdentity(user, app);
    RegCloseKey(user);
    if (startup_status != ERROR_SUCCESS || menu_status != ERROR_SUCCESS || identity_status != ERROR_SUCCESS) {
        MSIHANDLE message = MsiCreateRecord(3);
        if (message) {
            MsiRecordSetStringW(message, 0, L"DeskKit shell cleanup: startup status [1], desktop menu status [2], identity status [3].");
            MsiRecordSetInteger(message, 1, startup_status);
            MsiRecordSetInteger(message, 2, menu_status);
            MsiRecordSetInteger(message, 3, identity_status);
            MsiProcessMessage(install, INSTALLMESSAGE_INFO, message);
            MsiCloseHandle(message);
        }
        return ERROR_INSTALL_FAILURE;
    }
    return ERROR_SUCCESS;
}
