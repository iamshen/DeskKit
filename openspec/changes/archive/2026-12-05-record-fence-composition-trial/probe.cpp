#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <commctrl.h>
#include <ole2.h>
#include <dwmapi.h>
#include <dcomp.h>
#include <d3d11.h>
#include <d2d1_1.h>
#include <d2d1_1helper.h>
#include <dwrite.h>
#include <wrl/client.h>
#include <cstdio>
#include <cstdlib>
#include <cwchar>

using Microsoft::WRL::ComPtr;
constexpr int width = 320, height = 450, frameX = 35, frameY = 36;
constexpr UINT redrawFrame = WM_APP+1, hideFrame = WM_APP+2, probeState = WM_APP+3;
constexpr COLORREF backdrop = RGB(26, 58, 103);
constexpr wchar_t hostClass[] = L"DeskKitCompositionProbeHost";
constexpr wchar_t frameClass[] = L"DeskKitCompositionProbeFrame";
HWND frame, headerButton;
bool alternate, hardwareOnly, warpOnly, usedWarp;
int revision;

[[noreturn]] void fail(const char* operation, unsigned long error)
{
    std::fprintf(stderr, "%s: 0x%08lX\n", operation, error);
    std::fflush(stderr);
    ExitProcess(2);
}

void check(HRESULT value, const char* operation)
{
    if (FAILED(value)) fail(operation, static_cast<unsigned long>(value));
}

struct Library
{
    HMODULE handle;
    explicit Library(const wchar_t* name) : handle(LoadLibraryW(name))
    {
        if (!handle) fail("LoadLibraryW", GetLastError());
    }

    ~Library() { FreeLibrary(handle); }

    template<typename Function> Function symbol(const char* name) const
    {
        auto address = GetProcAddress(handle, name);
        if (!address) fail(name, GetLastError());
        return reinterpret_cast<Function>(address);
    }
};

class OleTarget final : public IDropTarget
{
    ULONG references = 1;

public:
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID type, void** result) override
    {
        if (!result) return E_POINTER;
        *result = nullptr;
        if (type != __uuidof(IUnknown) && type != __uuidof(IDropTarget)) return E_NOINTERFACE;
        *result = static_cast<IDropTarget*>(this);
        AddRef();
        return S_OK;
    }

    ULONG STDMETHODCALLTYPE AddRef() override { return ++references; }
    ULONG STDMETHODCALLTYPE Release() override
    {
        const ULONG remaining = --references;
        if (!remaining) delete this;
        return remaining;
    }

    HRESULT STDMETHODCALLTYPE DragEnter(IDataObject*, DWORD, POINTL, DWORD* effect) override
    {
        if (effect) *effect = DROPEFFECT_NONE;
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE DragOver(DWORD, POINTL, DWORD* effect) override
    {
        if (effect) *effect = DROPEFFECT_NONE;
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE DragLeave() override { return S_OK; }

    HRESULT STDMETHODCALLTYPE Drop(IDataObject*, DWORD, POINTL, DWORD* effect) override
    {
        if (effect) *effect = DROPEFFECT_NONE;
        return S_OK;
    }
};

class Surface final
{
public:
    HDC dc = CreateCompatibleDC(nullptr);
    void* pixels = nullptr;

    Surface()
    {
        if (!dc) fail("CreateCompatibleDC", GetLastError());
        BITMAPINFO info{};
        info.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = width;
        info.bmiHeader.biHeight = -height;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        info.bmiHeader.biCompression = BI_RGB;
        bitmap = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &pixels, nullptr, 0);
        if (!bitmap) fail("CreateDIBSection", GetLastError());
        prior = SelectObject(dc, bitmap);
        if (!prior || prior == HGDI_ERROR) fail("SelectObject", GetLastError());
    }

    ~Surface()
    {
        SelectObject(dc, prior);
        DeleteObject(bitmap);
        DeleteDC(dc);
    }

    Surface(const Surface&) = delete;
    Surface& operator=(const Surface&) = delete;

private:
    HBITMAP bitmap = nullptr;
    HGDIOBJ prior = nullptr;
};

void drawFixture(Surface& bitmap)
{
    Library d2d(L"d2d1.dll"), dwrite(L"dwrite.dll");
    using D2DFactory = HRESULT (WINAPI*)(D2D1_FACTORY_TYPE, REFIID, const D2D1_FACTORY_OPTIONS*, void**);
    using DWFactory = HRESULT (WINAPI*)(DWRITE_FACTORY_TYPE, REFIID, IUnknown**);
    ComPtr<ID2D1Factory> factory;
    ComPtr<IDWriteFactory> text;
    check(d2d.symbol<D2DFactory>("D2D1CreateFactory")(D2D1_FACTORY_TYPE_SINGLE_THREADED, __uuidof(ID2D1Factory), nullptr, reinterpret_cast<void**>(factory.GetAddressOf())), "D2D1CreateFactory");
    check(dwrite.symbol<DWFactory>("DWriteCreateFactory")(DWRITE_FACTORY_TYPE_ISOLATED, __uuidof(IDWriteFactory),
          reinterpret_cast<IUnknown**>(text.GetAddressOf())), "DWriteCreateFactory");
    ComPtr<ID2D1DCRenderTarget> target;
    auto props = D2D1::RenderTargetProperties(D2D1_RENDER_TARGET_TYPE_SOFTWARE,
        D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED));
    check(factory->CreateDCRenderTarget(&props,&target), "CreateDCRenderTarget");
    RECT portion{0,0,width,height};
    check(target->BindDC(bitmap.dc,&portion), "BindDC");
    ComPtr<ID2D1SolidColorBrush> color;
    check(target->CreateSolidColorBrush(D2D1::ColorF(0,0,0), &color), "CreateSolidColorBrush");
    ComPtr<IDWriteTextFormat> format;
    check(text->CreateTextFormat(L"Segoe UI", nullptr, DWRITE_FONT_WEIGHT_NORMAL, DWRITE_FONT_STYLE_NORMAL,
        DWRITE_FONT_STRETCH_NORMAL, 15, L"en-US", &format), "CreateTextFormat");
    target->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
    auto rect = [&](float x1, float y1, float x2, float y2, D2D1_COLOR_F fill) {
        color->SetColor(fill);
        target->FillRectangle(D2D1::RectF(x1,y1,x2,y2),color.Get());
    };
    target->BeginDraw();
    target->Clear(D2D1::ColorF(0,0,0,0));
    rect(0,0,320,44,D2D1::ColorF(.13f,.28f,.5f,1));
    rect(0,44,320,380,D2D1::ColorF(.70f,.35f,.22f,.56f));
    rect(0,380,272,450,D2D1::ColorF(.70f,.35f,.22f,.56f));
    rect(19,80,70,132,revision ? D2D1::ColorF(.81f,.25f,.15f,1) : D2D1::ColorF(.16f,.67f,.38f,1));
    rect(274,6,310,36,D2D1::ColorF(.82f,.85f,.90f,1));
    color->SetColor(D2D1::ColorF(.92f,.95f,1,1));
    constexpr wchar_t title[] = L"DeskKit composition fixture";
    constexpr wchar_t buttonText[] = L"Menu";
    target->DrawText(title, ARRAYSIZE(title)-1, format.Get(), D2D1::RectF(12, 9, 270, 34), color.Get());
    color->SetColor(D2D1::ColorF(.1f,.13f,.19f,1));
    target->DrawText(buttonText, ARRAYSIZE(buttonText)-1, format.Get(), D2D1::RectF(276, 11, 310, 35), color.Get());
    for (int i=0; i<12; ++i)
    {
        wchar_t file[32]{};
        swprintf_s(file,L"fixture-%02d.txt",i+1);
        float dx=86.f*(i%3)+10, dy=153.f+51.f*(i/3);
        target->DrawText(file, static_cast<UINT32>(wcslen(file)), format.Get(),
            D2D1::RectF(dx,dy,dx+84,dy+23),color.Get());
    }
    check(target->EndDraw(), "EndDraw CPU fixture");
}

class Composition final
{
    Library d2d{L"d2d1.dll"};
    Library d3d{L"d3d11.dll"};
    Library dcomp{L"dcomp.dll"};
    ComPtr<IDCompositionDesktopDevice> device;
    ComPtr<IDCompositionTarget> target;
    ComPtr<IDCompositionVisual2> visual;
    ComPtr<IDCompositionSurface> surface;

public:
    Composition()
    {
        ComPtr<ID3D11Device> device3d;
        auto open3d = d3d.symbol<decltype(&D3D11CreateDevice)>("D3D11CreateDevice");
        HRESULT hr = E_FAIL;
        if (!warpOnly)
            hr = open3d(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                        nullptr, 0, D3D11_SDK_VERSION, &device3d, nullptr, nullptr);
        if (FAILED(hr) && !hardwareOnly)
        {
            usedWarp = true;
            hr = open3d(nullptr, D3D_DRIVER_TYPE_WARP, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                        nullptr, 0, D3D11_SDK_VERSION, &device3d, nullptr, nullptr);
        }
        check(hr, "D3D11CreateDevice");
        ComPtr<IDXGIDevice> dxgi;
        check(device3d.As(&dxgi), "IDXGIDevice");
        ComPtr<ID2D1Device> device2d;
        using Create2d = HRESULT (WINAPI*)(IDXGIDevice*, const D2D1_CREATION_PROPERTIES*, ID2D1Device**);
        check(d2d.symbol<Create2d>("D2D1CreateDevice")(dxgi.Get(), nullptr, &device2d), "D2D1CreateDevice");
        check(dcomp.symbol<decltype(&DCompositionCreateDevice2)>("DCompositionCreateDevice2")(device2d.Get(),
              IID_PPV_ARGS(&device)), "DCompositionCreateDevice2");
        check(device->CreateTargetForHwnd(frame, FALSE, &target), "CreateTargetForHwnd child");
        check(device->CreateVisual(&visual), "CreateVisual");
        check(device->CreateSurface(width, height, DXGI_FORMAT_B8G8R8A8_UNORM,
              DXGI_ALPHA_MODE_PREMULTIPLIED, &surface), "CreateSurface");
        check(visual->SetContent(surface.Get()), "SetContent");
        check(target->SetRoot(visual.Get()), "SetRoot");
    }

    void Present(const Surface& bitmap)
    {
        POINT offset{};
        ComPtr<ID2D1DeviceContext> dc;
        check(surface->BeginDraw(nullptr,IID_PPV_ARGS(&dc),&offset), "Composition BeginDraw");
        ComPtr<ID2D1Bitmap1> uploaded;
        auto props = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_NONE,
            D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM,D2D1_ALPHA_MODE_PREMULTIPLIED));
        check(dc->CreateBitmap(D2D1::SizeU(width,height),bitmap.pixels,width*4,&props,&uploaded), "CreateBitmap upload");
        dc->SetDpi(96,96);
        dc->Clear(D2D1::ColorF(0,0,0,0));
        dc->SetTransform(D2D1::Matrix3x2F::Identity());
        dc->DrawBitmap(uploaded.Get(),D2D1::RectF(static_cast<float>(offset.x),static_cast<float>(offset.y),
            static_cast<float>(offset.x+width),static_cast<float>(offset.y+height)),
            1.0f,D2D1_BITMAP_INTERPOLATION_MODE_NEAREST_NEIGHBOR);
        uploaded.Reset();
        dc.Reset();
        check(surface->EndDraw(), "Composition EndDraw");
        check(device->Commit(), "Commit");
    }
};

Composition* composition;
void present()
{
    Surface bitmap;
    drawFixture(bitmap);
    if (alternate)
    {
        composition->Present(bitmap);
    }
    else
    {
        SIZE size{width,height};
        POINT zero{};
        BLENDFUNCTION blend{AC_SRC_OVER,0,255,AC_SRC_ALPHA};
        if (!UpdateLayeredWindow(frame,nullptr,nullptr,&size,bitmap.dc,&zero,0,&blend,ULW_ALPHA))
            fail("UpdateLayeredWindow", GetLastError());
    }
}

LRESULT CALLBACK silentButton(HWND h, UINT msg, WPARAM w, LPARAM l, UINT_PTR, DWORD_PTR)
{
    if (msg==WM_PAINT) { PAINTSTRUCT paint{}; BeginPaint(h,&paint); EndPaint(h,&paint); return 0; }
    if (msg==WM_PRINTCLIENT || msg==WM_ERASEBKGND) return 1;
    return DefSubclassProc(h,msg,w,l);
}

void applyHitMask()
{
    HRGN whole=CreateRectRgn(0,0,width,height), hole=CreateRectRgn(272,380,width,height);
    if(!whole || !hole || CombineRgn(whole,whole,hole,RGN_DIFF)==ERROR) fail("CombineRgn",GetLastError());
    DeleteObject(hole);
    if(!SetWindowRgn(frame,whole,FALSE)) fail("SetWindowRgn",GetLastError());
}

LRESULT CALLBACK hostProc(HWND h, UINT message, WPARAM w, LPARAM l)
{
    switch(message)
    {
        case WM_PAINT:
        {
            PAINTSTRUCT paint{};
            HDC dc=BeginPaint(h,&paint);
            HBRUSH brush=CreateSolidBrush(backdrop);
            FillRect(dc,&paint.rcPaint,brush);
            DeleteObject(brush);
            EndPaint(h,&paint);
            return 0;
        }
        case WM_CLOSE:
            RevokeDragDrop(frame);
            DestroyWindow(h);
            return 0;
        case WM_DESTROY:
            PostQuitMessage(0);
            return 0;
        case redrawFrame:
            ++revision;
            present();
            return revision;
        case hideFrame:
            ShowWindow(frame, w ? SW_SHOWNA : SW_HIDE);
            return 1;
        case WM_APP+4:
            if (w) applyHitMask();
            else if (!SetWindowRgn(frame,nullptr,FALSE)) fail("ClearWindowRgn",GetLastError());
            return 1;
        case WM_APP+5:
            delete composition;
            composition=nullptr;
            return 1;
        case probeState:
            return (GetPropW(frame,L"OleDropTargetInterface")!=nullptr ? 1 : 0) |
                (usedWarp ? 2 : 0) | (IsWindow(headerButton) ? 4 : 0);
    }
    return DefWindowProcW(h,message,w,l);
}

LRESULT CALLBACK childProc(HWND h, UINT message, WPARAM w, LPARAM l)
{
    if(message==WM_ERASEBKGND) return 1;
    if(message==WM_PAINT) { PAINTSTRUCT paint{}; BeginPaint(h,&paint); EndPaint(h,&paint); return 0; }
    return DefWindowProcW(h,message,w,l);
}

int wmain(int argc, wchar_t** argv)
{
    alternate=argc>1 && wcscmp(argv[1],L"dcomp")==0;
    if(argc>2) { hardwareOnly=wcscmp(argv[2],L"hardware")==0; warpOnly=wcscmp(argv[2],L"warp")==0; }
    if (!SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
        fail("Per Monitor V2",GetLastError());
    check(OleInitialize(nullptr), "OleInitialize");
    HINSTANCE module=GetModuleHandleW(nullptr);
    WNDCLASSW wc{};
    wc.hInstance=module;
    wc.lpfnWndProc=hostProc;
    wc.lpszClassName=hostClass;
    if(!RegisterClassW(&wc)) fail("RegisterClassW parent",GetLastError());
    wc.lpfnWndProc=childProc;
    wc.lpszClassName=frameClass;
    if(!RegisterClassW(&wc)) fail("RegisterClassW child",GetLastError());
    RECT area{};
    if (!SystemParametersInfoW(SPI_GETWORKAREA,0,&area,0)) fail("SPI_GETWORKAREA",GetLastError());
    HWND host=CreateWindowExW(WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE|WS_EX_TOPMOST,hostClass,L"DeskKit isolated composition probe",
        WS_POPUP,area.right-420,area.bottom-548,400,530,nullptr,nullptr,module,nullptr);
    if(!host) fail("CreateWindowExW parent",GetLastError());
    frame=CreateWindowExW(alternate ? WS_EX_NOREDIRECTIONBITMAP : WS_EX_LAYERED,frameClass,L"",
        WS_CHILD|WS_VISIBLE,frameX,frameY,width,height,host,nullptr,module,nullptr);
    if(!frame) fail("CreateWindowExW child",GetLastError());
    headerButton=CreateWindowExW(0,L"BUTTON",L"格子设置",WS_CHILD|WS_VISIBLE|WS_TABSTOP|BS_PUSHBUTTON,
        274,6,36,30,frame,nullptr,module,nullptr);
    if(!headerButton || !SetWindowSubclass(headerButton,silentButton,1,0))
        fail("Native BUTTON",GetLastError());
    if(alternate) applyHitMask();
    auto drop=new OleTarget;
    check(RegisterDragDrop(frame,drop), "RegisterDragDrop");
    drop->Release();
    ShowWindow(host,SW_SHOWNOACTIVATE);
    UpdateWindow(host);
    if (alternate) composition=new Composition();
    present();
    std::printf("ready %llu %llu %llu\n",reinterpret_cast<unsigned long long>(host),
                reinterpret_cast<unsigned long long>(frame),reinterpret_cast<unsigned long long>(headerButton));
    std::fflush(stdout);
    MSG message;
    while (GetMessageW(&message,nullptr,0,0)>0)
    {
        TranslateMessage(&message);
        DispatchMessageW(&message);
    }
    delete composition;
    OleUninitialize();
    return 0;
}
