#define UNICODE
#define _UNICODE
#include <windows.h>

void __cdecl __security_init_cookie(void);

typedef struct argument {
    const WCHAR *text;
    SIZE_T length;
} ARGUMENT;

static BOOL separator(WCHAR character)
{
    return character == L' ' || character == L'\t';
}

static BOOL next_argument(const WCHAR **cursor, ARGUMENT *argument)
{
    const WCHAR *position = *cursor;
    while (separator(*position))
        ++position;
    if (!*position) {
        *cursor = position;
        return FALSE;
    }

    const BOOL quoted = *position == L'"';
    argument->text = quoted ? ++position : position;
    while (*position && *position != L'"' && (quoted || !separator(*position)))
        ++position;
    argument->length = (SIZE_T)(position - argument->text);
    if (quoted) {
        if (*position++ != L'"' || (*position && !separator(*position)))
            return FALSE;
    } else if (*position == L'"') {
        return FALSE;
    }

    *cursor = position;
    return TRUE;
}

static BOOL equals(ARGUMENT argument, const WCHAR *value)
{
    for (SIZE_T i = 0; i < argument.length; ++i) {
        if (!value[i] || value[i] != argument.text[i])
            return FALSE;
    }
    return value[argument.length] == L'\0';
}

static BOOL token_valid(ARGUMENT token)
{
    if (token.length != 32)
        return FALSE;
    for (SIZE_T i = 0; i < token.length; ++i) {
        WCHAR digit = token.text[i];
        if ((digit < L'0' || digit > L'9') && (digit < L'a' || digit > L'f') &&
            (digit < L'A' || digit > L'F'))
            return FALSE;
    }
    return TRUE;
}

static BOOL number(ARGUMENT argument, ULONGLONG *result)
{
    *result = 0;
    for (SIZE_T i = 0; i < argument.length; ++i) {
        WCHAR character = argument.text[i];
        if (character < L'0' || character > L'9')
            return FALSE;
        unsigned digit = (unsigned)(character - L'0');
        if (*result > (~0ULL - digit) / 10)
            return FALSE;
        *result = *result * 10 + digit;
    }
    return *result != 0;
}

static DWORD restore(void)
{
    const DWORD pathCapacity = 32768;
    const WCHAR appName[] = L"DeskKit.exe";
    HANDLE heap = GetProcessHeap();
    WCHAR *path = HeapAlloc(heap, 0, pathCapacity * sizeof(WCHAR));
    if (!path)
        return 1;

    DWORD length = GetModuleFileNameW(NULL, path, pathCapacity);
    WCHAR *command = NULL;
    PROCESS_INFORMATION child = { 0 };
    BOOL started = FALSE;
    if (length && length < pathCapacity) {
        while (length && path[length - 1] != L'\\')
            --length;
        if (length && length + ARRAYSIZE(appName) <= pathCapacity) {
            lstrcpynW(path + length, appName, (int)(pathCapacity - length));
            const WCHAR *original = GetCommandLineW();
            SIZE_T commandLength = 0;
            while (original[commandLength])
                ++commandLength;
            command = HeapAlloc(heap, 0, (commandLength + 1) * sizeof(WCHAR));
            if (command) {
                lstrcpynW(command, original, (int)commandLength + 1);
                STARTUPINFOW startup;
                GetStartupInfoW(&startup);
                startup.dwFlags = 0;
                // The existing managed entry validates the snapshot again.
                started = CreateProcessW(path, command, NULL, NULL, FALSE, CREATE_NO_WINDOW,
                    NULL, NULL, &startup, &child);
            }
        }
    }

    if (command)
        HeapFree(heap, 0, command);
    HeapFree(heap, 0, path);
    if (!started)
        return 1;
    CloseHandle(child.hThread);
    DWORD exitCode = 1;
    if (WaitForSingleObject(child.hProcess, INFINITE) == WAIT_OBJECT_0)
        GetExitCodeProcess(child.hProcess, &exitCode);
    CloseHandle(child.hProcess);
    return exitCode;
}

static HANDLE open_recovery_event(const WCHAR *prefix, ARGUMENT token, DWORD access)
{
    // A single, fixed-size BSS buffer avoids CRT formatting and heap setup in idle guards.
    static WCHAR name[128];
    int prefixLength = lstrlenW(prefix);
    if (prefixLength > (int)ARRAYSIZE(name) - 33)
        return NULL;
    lstrcpynW(name, prefix, (int)ARRAYSIZE(name));
    lstrcpynW(name + prefixLength, token.text, 33);
    return OpenEventW(access, FALSE, name);
}

static DWORD watch(void)
{
    const WCHAR *cursor = GetCommandLineW();
    ARGUMENT executable, mode, cache, token, pid, ticks, extra;
    if (!next_argument(&cursor, &executable) || !next_argument(&cursor, &mode) ||
        !equals(mode, L"--watch-icon-recovery") || !next_argument(&cursor, &cache) ||
        !next_argument(&cursor, &token) || !token_valid(token) ||
        !next_argument(&cursor, &pid) || !next_argument(&cursor, &ticks) || next_argument(&cursor, &extra) || *cursor)
        return 1;
    ULONGLONG processId, creationTicks;
    if (!number(pid, &processId) || processId > MAXDWORD || !number(ticks, &creationTicks))
        return 1;

    HANDLE owner = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, (DWORD)processId);
    if (!owner)
        return GetLastError() == ERROR_INVALID_PARAMETER ? restore() : 1;
    FILETIME created, exited, kernel, user;
    if (!GetProcessTimes(owner, &created, &exited, &kernel, &user)) {
        CloseHandle(owner);
        return 1;
    }
    ULARGE_INTEGER birth;
    birth.LowPart = created.dwLowDateTime;
    birth.HighPart = created.dwHighDateTime;
    if (birth.QuadPart + 504911232000000000ULL != creationTicks) {
        CloseHandle(owner);
        return restore();
    }

    HANDLE release = open_recovery_event(L"Local\\DeskKit_IconRecoveryReleased_", token, SYNCHRONIZE);
    HANDLE ready = open_recovery_event(L"Local\\DeskKit_IconRecoveryReady_", token, EVENT_MODIFY_STATE);
    DWORD outcome = WAIT_FAILED;
    if (ready && release && SetEvent(ready)) {
        CloseHandle(ready);
        ready = NULL;
        HANDLE waits[] = { release, owner };
        outcome = WaitForMultipleObjects(ARRAYSIZE(waits), waits, FALSE, INFINITE);
    }

    if (ready)
        CloseHandle(ready);
    if (release)
        CloseHandle(release);
    CloseHandle(owner);
    return outcome == WAIT_OBJECT_0 ? 0 : outcome == WAIT_OBJECT_0 + 1 ? restore() : 1;
}

void WINAPI GuardEntry(void)
{
    __security_init_cookie();
    ExitProcess(watch());
}
