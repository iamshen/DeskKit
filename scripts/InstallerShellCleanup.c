#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <msiquery.h>
#include <shlobj.h>
#include <wchar.h>

static const WCHAR start_key[] = L"Software\\Microsoft\\Windows\\CurrentVersion\\Run";
static const WCHAR menu_key[] = L"Software\\Classes\\DesktopBackground\\Shell";
static const WCHAR group_name[] = L"DeskKit.DesktopMenu";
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
    RegCloseKey(user);
    if (startup_status != ERROR_SUCCESS || menu_status != ERROR_SUCCESS) {
        MSIHANDLE message = MsiCreateRecord(2);
        if (message) {
            MsiRecordSetStringW(message, 0, L"DeskKit shell cleanup: startup status [1], desktop menu status [2].");
            MsiRecordSetInteger(message, 1, startup_status);
            MsiRecordSetInteger(message, 2, menu_status);
            MsiProcessMessage(install, INSTALLMESSAGE_INFO, message);
            MsiCloseHandle(message);
        }
        return ERROR_INSTALL_FAILURE;
    }
    return ERROR_SUCCESS;
}
