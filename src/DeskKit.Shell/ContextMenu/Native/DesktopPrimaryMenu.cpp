#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <strsafe.h>
#include <new>

// This handler is limited to the packaged system COM surrogate.
static HMODULE module;
static long instances;
static const CLSID MenuClass = {0xba603162,0xdd2f,0x4e86,{0x99,0x40,0xf8,0x99,0x06,0x53,0x90,0xad}};
struct Verb { const wchar_t* title; const wchar_t* action; EXPCMDFLAGS flags = ECF_DEFAULT; };
static const Verb verbs[] = {
    { L"新建格子", L"new-fence" },
    { L"新建桌面便签", L"new-note" },
    { L"映射文件夹到桌面", L"map-folder" },
    { L"最近文档", L"recent", ECF_SEPARATORAFTER },
    { L"一键整理桌面", L"organize" },
    { L"隐藏或显示桌面图标", L"toggle-visibility" },
    { L"快捷搜索", L"search" },
    { L"月历", L"calendar", ECF_SEPARATORAFTER },
    { L"设置中心", L"settings", ECF_SEPARATORAFTER },
    { L"退出并恢复原生桌面", L"exit" },
};
static constexpr int VerbCount = ARRAYSIZE(verbs);
static bool InSurrogate() {
    wchar_t path[MAX_PATH];
    if (!GetModuleFileNameW(nullptr, path, ARRAYSIZE(path))) return false;
    return lstrcmpiW(PathFindFileNameW(path), L"dllhost.exe") == 0;
}
static HRESULT AppPath(wchar_t (&path)[MAX_PATH]) {
    DWORD length = GetModuleFileNameW(module, path, ARRAYSIZE(path));
    if (length == 0 || length >= ARRAYSIZE(path)) return E_FAIL;
    *PathFindFileNameW(path) = 0;
    return StringCchCatW(path, ARRAYSIZE(path), L"DeskKit.exe");
}
static bool IsEnabled() {
    const wchar_t group[] = L"Software\\Classes\\DesktopBackground\\Shell\\DeskKit.DesktopMenu";
    DWORD type = 0, marker = 0, bytes = sizeof(marker);
    if (RegGetValueW(HKEY_CURRENT_USER, group, L"DeskKitRegistration", RRF_RT_REG_DWORD, &type, &marker, &bytes) != ERROR_SUCCESS || marker != 1)
        return false;
    bytes = sizeof(marker);
    if (RegGetValueW(HKEY_CURRENT_USER, group, L"ModernEnabled", RRF_RT_REG_DWORD, &type, &marker, &bytes) != ERROR_SUCCESS || marker != 1)
        return false;
    wchar_t expected[MAX_PATH], registered[MAX_PATH];
    if (FAILED(AppPath(expected))) return false;
    bytes = sizeof(registered);
    if (RegGetValueW(HKEY_CURRENT_USER, L"Software\\DeskKit\\DesktopMenuIdentity", L"AppPath", RRF_RT_REG_SZ,
        &type, registered, &bytes) != ERROR_SUCCESS)
        return false;
    return lstrcmpiW(expected, registered) == 0;
}
class Enumerator final : public IEnumExplorerCommand {
    ULONG references = 1;
    int next;
public:
    explicit Enumerator(int start = 0) : next(start) { InterlockedIncrement(&instances); }
    ~Enumerator() { InterlockedDecrement(&instances); }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (iid != IID_IUnknown && iid != IID_IEnumExplorerCommand) return E_NOINTERFACE;
        *out = this;
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++references; }
    ULONG STDMETHODCALLTYPE Release() override { ULONG count = --references; if (!count) delete this; return count; }
    HRESULT STDMETHODCALLTYPE Next(ULONG count, IExplorerCommand** out, ULONG* fetched) override;
    HRESULT STDMETHODCALLTYPE Skip(ULONG count) override {
        if (count > (ULONG)(VerbCount - next)) { next = VerbCount; return S_FALSE; }
        next += count; return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Reset() override { next = 0; return S_OK; }
    HRESULT STDMETHODCALLTYPE Clone(IEnumExplorerCommand** out) override {
        if (!out) return E_POINTER;
        *out = new (std::nothrow) Enumerator(next);
        return *out ? S_OK : E_OUTOFMEMORY;
    }
};
class Command final : public IExplorerCommand {
    ULONG references = 1;
    int index;
public:
    explicit Command(int verb = -1) : index(verb) { InterlockedIncrement(&instances); }
    ~Command() { InterlockedDecrement(&instances); }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (iid != IID_IUnknown && iid != IID_IExplorerCommand) return E_NOINTERFACE;
        *out = this;
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++references; }
    ULONG STDMETHODCALLTYPE Release() override { ULONG count = --references; if (!count) delete this; return count; }
    HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray*, LPWSTR* title) override {
        return SHStrDupW(index < 0 ? L"DeskKit" : verbs[index].title, title);
    }
    HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*, LPWSTR* icon) override {
        if (!icon) return E_POINTER;
        *icon = nullptr;
        if (index >= 0) return E_NOTIMPL;
        wchar_t path[MAX_PATH];
        HRESULT result = AppPath(path);
        return SUCCEEDED(result) ? SHStrDupW(path, icon) : result;
    }
    HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*, LPWSTR* tooltip) override {
        if (!tooltip) return E_POINTER;
        *tooltip = nullptr;
        return E_NOTIMPL;
    }
    HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* name) override {
        if (!name) return E_POINTER;
        *name = MenuClass;
        if (index >= 0) name->Data1 += index + 1;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetState(IShellItemArray*, BOOL, EXPCMDSTATE* state) override {
        if (!state) return E_POINTER;
        *state = IsEnabled() ? ECS_ENABLED : ECS_HIDDEN;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray*, IBindCtx*) override {
        if (index < 0 || !IsEnabled()) return E_NOTIMPL;
        wchar_t path[MAX_PATH], args[MAX_PATH + 64];
        HRESULT result = AppPath(path);
        if (FAILED(result)) return result;
        result = StringCchPrintfW(args, ARRAYSIZE(args), L"\"%ls\" --desktop-menu-action %ls", path, verbs[index].action);
        if (FAILED(result)) return result;
        STARTUPINFOW startup = { sizeof(startup) };
        PROCESS_INFORMATION process = {};
        if (!CreateProcessW(path, args, nullptr, nullptr, FALSE, 0, nullptr, nullptr, &startup, &process))
            return HRESULT_FROM_WIN32(GetLastError());
        CloseHandle(process.hThread);
        CloseHandle(process.hProcess);
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* flags) override {
        if (!flags) return E_POINTER;
        *flags = index < 0 ? ECF_HASSUBCOMMANDS : verbs[index].flags;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (index >= 0) return E_NOTIMPL;
        *out = new (std::nothrow) Enumerator;
        return *out ? S_OK : E_OUTOFMEMORY;
    }
};
HRESULT Enumerator::Next(ULONG count, IExplorerCommand** out, ULONG* fetched) {
    if (!out || (!fetched && count != 1)) return E_POINTER;
    ULONG total = 0;
    while (total < count && next < VerbCount) {
        out[total] = new (std::nothrow) Command(next);
        if (!out[total]) {
            while (total) out[--total]->Release();
            if (fetched) *fetched = 0;
            return E_OUTOFMEMORY;
        }
        ++total;
        ++next;
    }
    if (fetched) *fetched = total;
    return total == count ? S_OK : S_FALSE;
}
class Factory final : public IClassFactory {
    ULONG references = 1;
public:
    Factory() { InterlockedIncrement(&instances); }
    ~Factory() { InterlockedDecrement(&instances); }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (iid != IID_IUnknown && iid != IID_IClassFactory) return E_NOINTERFACE;
        *out = this;
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++references; }
    ULONG STDMETHODCALLTYPE Release() override { ULONG count = --references; if (!count) delete this; return count; }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID iid, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (outer) return CLASS_E_NOAGGREGATION;
        Command* command = new (std::nothrow) Command;
        if (!command) return E_OUTOFMEMORY;
        HRESULT result = command->QueryInterface(iid, out);
        command->Release();
        return result;
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) override {
        if (lock) InterlockedIncrement(&instances); else InterlockedDecrement(&instances);
        return S_OK;
    }
};
HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID iid, void** out) {
    if (!out) return E_POINTER;
    *out = nullptr;
    if (clsid != MenuClass || !InSurrogate()) return CLASS_E_CLASSNOTAVAILABLE;
    Factory* factory = new (std::nothrow) Factory;
    if (!factory) return E_OUTOFMEMORY;
    HRESULT result = factory->QueryInterface(iid, out);
    factory->Release();
    return result;
}
HRESULT __stdcall DllCanUnloadNow() { return instances ? S_FALSE : S_OK; }
BOOL WINAPI DllMain(HMODULE handle, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) module = handle;
    return TRUE;
}
