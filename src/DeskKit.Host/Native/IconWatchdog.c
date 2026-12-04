#define UNICODE
#define _UNICODE
#include <windows.h>
#include <wchar.h>
#include <stdlib.h>

static int restore(void)
{
    WCHAR executable[32768];
    DWORD length = GetModuleFileNameW(NULL, executable, ARRAYSIZE(executable));
    if (!length || length >= ARRAYSIZE(executable))
        return 1;
    WCHAR *name = wcsrchr(executable, L'\\');
    if (!name || wcscpy_s(name + 1, ARRAYSIZE(executable) - (name + 1 - executable), L"DeskKit.exe"))
        return 1;
    // The existing managed entry validates the token, snapshot and process lifetime again.
    WCHAR *command = _wcsdup(GetCommandLineW());
    STARTUPINFOW startup = { sizeof(startup) };
    PROCESS_INFORMATION child = { 0 };
    BOOL started = command && CreateProcessW(executable, command, NULL, NULL, FALSE,
        CREATE_NO_WINDOW, NULL, NULL, &startup, &child);
    free(command);
    if (!started)
        return 1;
    CloseHandle(child.hThread);
    DWORD result = 1;
    if (WaitForSingleObject(child.hProcess, INFINITE) == WAIT_OBJECT_0)
        GetExitCodeProcess(child.hProcess, &result);
    CloseHandle(child.hProcess);
    return (int)result;
}

int wmain(int argc, wchar_t **argv)
{
    if (argc != 6 || wcscmp(argv[1], L"--watch-icon-recovery") ||
        wcslen(argv[3]) != 32 || wcsspn(argv[3], L"0123456789abcdefABCDEF") != 32)
        return 1;
    wchar_t *end;
    unsigned long pid = wcstoul(argv[4], &end, 10);
    if (!pid || *end)
        return 1;
    unsigned long long ticks = _wcstoui64(argv[5], &end, 10);
    if (!ticks || *end)
        return 1;
    HANDLE owner = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    if (!owner)
        return GetLastError() == ERROR_INVALID_PARAMETER ? restore() : 1;
    FILETIME created, exited, kernel, user;
    if (!GetProcessTimes(owner, &created, &exited, &kernel, &user))
        return 1;
    ULARGE_INTEGER birth;
    birth.LowPart = created.dwLowDateTime;
    birth.HighPart = created.dwHighDateTime;
    if (birth.QuadPart + 504911232000000000ULL != ticks)
        return restore();

    WCHAR name[128];
    swprintf_s(name, ARRAYSIZE(name), L"Local\\DeskKit_IconRecoveryReleased_%ls", argv[3]);
    HANDLE release = OpenEventW(SYNCHRONIZE, FALSE, name);
    swprintf_s(name, ARRAYSIZE(name), L"Local\\DeskKit_IconRecoveryReady_%ls", argv[3]);
    HANDLE ready = OpenEventW(EVENT_MODIFY_STATE, FALSE, name);
    if (!ready || !release || !SetEvent(ready))
        return 1;
    CloseHandle(ready);
    HANDLE waits[] = { release, owner };
    DWORD outcome = WaitForMultipleObjects(2, waits, FALSE, INFINITE);
    CloseHandle(release);
    CloseHandle(owner);
    return outcome == WAIT_OBJECT_0 ? 0 : outcome == WAIT_OBJECT_0 + 1 ? restore() : 1;
}
