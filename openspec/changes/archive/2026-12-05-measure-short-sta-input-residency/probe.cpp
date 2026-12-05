#define UNICODE
#define _UNICODE
#include <windows.h>
#include <ole2.h>
#include <cstdio>
#include <cstdlib>
#include <cwchar>

namespace
{
constexpr UINT OpenEditor = WM_APP + 1;
constexpr UINT ExitAuxiliary = WM_APP + 2;
constexpr UINT CheckMainOle = WM_APP + 3;
constexpr wchar_t HostClass[] = L"DeskKit.StaInputFixture.Host";
constexpr wchar_t EditClass[] = L"DeskKit.StaInputFixture.Editor";
constexpr int EditId = 302;
bool auxiliary;
HANDLE worker;

[[noreturn]] void fail(const char* operation, DWORD status)
{
    std::fprintf(stderr, "%s failed (0x%08lx)\n", operation, status);
    std::exit(2);
}

void check(HRESULT status, const char* operation)
{
    if (FAILED(status))
        fail(operation, static_cast<DWORD>(status));
}

class DropTarget final : public IDropTarget
{
    ULONG count = 1;

public:
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void** object) override
    {
        if (iid == IID_IUnknown || iid == IID_IDropTarget)
        {
            *object = static_cast<IDropTarget*>(this);
            AddRef();
            return S_OK;
        }
        *object = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++count; }
    ULONG STDMETHODCALLTYPE Release() override
    {
        ULONG remaining = --count;
        if (!remaining)
            delete this;
        return remaining;
    }
    HRESULT STDMETHODCALLTYPE DragEnter(IDataObject*, DWORD, POINTL, DWORD* effect) override
    {
        *effect = DROPEFFECT_NONE;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE DragOver(DWORD, POINTL, DWORD* effect) override
    {
        *effect = DROPEFFECT_NONE;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE DragLeave() override { return S_OK; }
    HRESULT STDMETHODCALLTYPE Drop(IDataObject*, DWORD, POINTL, DWORD* effect) override
    {
        *effect = DROPEFFECT_NONE;
        return S_OK;
    }
};

bool IsSta()
{
    APTTYPE type;
    APTTYPEQUALIFIER reason;
    return SUCCEEDED(CoGetApartmentType(&type, &reason)) && (type == APTTYPE_STA || type == APTTYPE_MAINSTA);
}

void PrintEditor(HWND window, HWND edit)
{
    std::printf("editor %llu %llu %lu\n", reinterpret_cast<unsigned long long>(window),
        reinterpret_cast<unsigned long long>(edit), GetCurrentThreadId());
    std::fflush(stdout);
}

HWND MakeEditor()
{
    HINSTANCE instance = GetModuleHandleW(nullptr);
    HWND window = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST, EditClass, L"DeskKit STA input fixture",
        WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_CLIPCHILDREN,
        160, 140, 404, 164, nullptr, nullptr, instance, nullptr);
    if (!window)
        fail("Create editor frame", GetLastError());
    HWND edit = CreateWindowExW(WS_EX_CLIENTEDGE, L"EDIT", L"",
        WS_CHILD | WS_VISIBLE | WS_TABSTOP | ES_AUTOHSCROLL,
        16, 20, 354, 32, window, reinterpret_cast<HMENU>(static_cast<INT_PTR>(EditId)), instance, nullptr);
    if (!edit)
        fail("Create native EDIT", GetLastError());
    SendMessageW(edit, WM_SETFONT, reinterpret_cast<WPARAM>(GetStockObject(DEFAULT_GUI_FONT)), 0);
    ShowWindow(window, SW_SHOWNOACTIVATE);
    UpdateWindow(window);
    PrintEditor(window, edit);
    return window;
}

int Pump()
{
    MSG message;
    BOOL next;
    while ((next = GetMessageW(&message, nullptr, 0, 0)) > 0)
    {
        TranslateMessage(&message);
        DispatchMessageW(&message);
    }
    return next == -1 ? 1 : static_cast<int>(message.wParam);
}

DWORD WINAPI RunAuxiliary(void*)
{
    check(OleInitialize(nullptr), "Auxiliary OleInitialize");
    if (!IsSta())
        fail("Auxiliary apartment type", 0);
    HWND editor = MakeEditor();
    int result = Pump();
    if (IsWindow(editor))
        DestroyWindow(editor);
    OleUninitialize();
    std::puts("auxiliary-ole-uninitialized");
    std::fflush(stdout);
    return static_cast<DWORD>(result);
}

LRESULT CALLBACK EditorProc(HWND window, UINT message, WPARAM wp, LPARAM lp)
{
    // Closing the visible editor leaves either thread's message loop alive for a separate checkpoint.
    if (message == WM_CLOSE)
    {
        DestroyWindow(window);
        return 0;
    }
    return DefWindowProcW(window, message, wp, lp);
}

LRESULT CALLBACK HostProc(HWND hwnd, UINT message, WPARAM wp, LPARAM lp)
{
    switch (message)
    {
        case OpenEditor:
            if (auxiliary)
            {
                if (worker)
                    fail("Unexpected active worker", 0);
                worker = CreateThread(nullptr, 0, RunAuxiliary, nullptr, 0, nullptr);
                if (!worker)
                    fail("CreateThread", GetLastError());
            }
            else
                MakeEditor();
            return 1;
        case ExitAuxiliary:
            if (!worker || !PostThreadMessageW(GetThreadId(worker), WM_QUIT, 0, 0) ||
                WaitForSingleObject(worker, 5000) != WAIT_OBJECT_0)
                fail("Auxiliary message pump exit", GetLastError());
            DWORD result;
            if (!GetExitCodeThread(worker, &result) || result != 0)
                fail("Auxiliary thread exit code", 0);
            CloseHandle(worker);
            worker = nullptr;
            return 1;
        case CheckMainOle:
        {
            auto target = new DropTarget;
            HRESULT status = RegisterDragDrop(hwnd, target);
            target->Release();
            return IsSta() && status == DRAGDROP_E_ALREADYREGISTERED;
        }
        case WM_CLOSE:
            check(RevokeDragDrop(hwnd), "Revoke main OLE target");
            DestroyWindow(hwnd);
            return 0;
        case WM_DESTROY:
            PostQuitMessage(0);
            return 0;
    }
    return DefWindowProcW(hwnd, message, wp, lp);
}

void Register(const wchar_t* name, WNDPROC proc)
{
    WNDCLASSW info{};
    info.hInstance = GetModuleHandleW(nullptr);
    info.lpfnWndProc = proc;
    info.lpszClassName = name;
    info.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    info.hbrBackground = GetSysColorBrush(COLOR_WINDOW);
    if (!RegisterClassW(&info))
        fail("RegisterClassW", GetLastError());
}
}

int wmain(int argc, wchar_t** argv)
{
    if (argc != 2 || (std::wcscmp(argv[1], L"main") && std::wcscmp(argv[1], L"aux")))
        return 3;
    // This is an interactive fixture. Restrict it to the disposable Windows Sandbox account.
    wchar_t user[64]{};
    if (!GetEnvironmentVariableW(L"USERNAME", user, ARRAYSIZE(user)) || _wcsicmp(user, L"WDAGUtilityAccount"))
        return 3;
    auxiliary = std::wcscmp(argv[1], L"aux") == 0;
    if (!SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
        fail("Per-monitor awareness", GetLastError());
    check(OleInitialize(nullptr), "Main OleInitialize");
    if (!IsSta())
        fail("Main apartment type", 0);
    Register(HostClass, HostProc);
    Register(EditClass, EditorProc);
    HWND window = CreateWindowExW(WS_EX_TOOLWINDOW, HostClass, L"DeskKit fixture main OLE",
        WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU, 40, 40, 230, 80,
        nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
    if (!window)
        fail("Create host", GetLastError());
    auto target = new DropTarget;
    check(RegisterDragDrop(window, target), "Register main OLE target");
    target->Release();
    ShowWindow(window, SW_SHOWNOACTIVATE);
    std::printf("host %llu %lu\n", reinterpret_cast<unsigned long long>(window), GetCurrentThreadId());
    std::fflush(stdout);
    int result = Pump();
    OleUninitialize();
    return result;
}
