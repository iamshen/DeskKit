using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Desktop;

public static unsafe partial class DesktopManager
{
    private const string WindowClass = "DeskKit.DesktopHost";
    private const uint WsChild = 0x40000000;
    private const uint ToolLayeredTransparent = 0x000800A0;

    private readonly record struct Layer(nint Parent, nint Icons, nint IconList, nint Wallpaper);

    private static Layer? Locate()
    {
        nint shell = GetShellWindow();
        if (shell == 0 || ClassOf(shell) != "Progman")
            return null;
        GetWindowThreadProcessId(shell, out uint explorer);
        Layer? result = null;
        foreach (string kind in new[] { "Progman", "WorkerW" })
        {
            nint candidate = 0;
            while ((candidate = FindWindowExW(0, candidate, kind, null)) != 0)
            {
                GetWindowThreadProcessId(candidate, out uint pid);
                if (pid != explorer)
                    continue;
                nint icons = FindWindowExW(candidate, 0, "SHELLDLL_DefView", null);
                if (icons == 0)
                    continue;
                GetWindowThreadProcessId(icons, out uint viewPid);
                nint iconList = FindWindowExW(icons, 0, "SysListView32", null);
                if (result.HasValue || viewPid != explorer || GetParent(icons) != candidate ||
                    FindWindowExW(candidate, icons, "SHELLDLL_DefView", null) != 0 ||
                    iconList == 0)
                    return null;
                nint wallpaper = FindWindowExW(candidate, 0, "WorkerW", null);
                if (wallpaper != 0 && (!Above(icons, wallpaper) ||
                    FindWindowExW(candidate, wallpaper, "WorkerW", null) != 0))
                    return null;
                result = new(candidate, icons, iconList, wallpaper);
            }
        }
        return result;
    }

    private static bool Above(nint upper, nint lower)
    {
        for (nint sibling = GetWindow(upper, 2); sibling != 0; sibling = GetWindow(sibling, 2))
            if (sibling == lower)
                return true;
        return false;
    }

    private static string ClassOf(nint hwnd)
    {
        char* buffer = stackalloc char[128];
        return new string(buffer, 0, GetClassNameW(hwnd, buffer, 128));
    }

    public static void Activate(nint hwnd) => InvalidateRect(hwnd, 0, false);

    internal static bool CheckForClose()
    {
        var hwnd = Volatile.Read(ref mountedWindow);
        if (hwnd != 0 && PeekMessageW(out _, hwnd, 0x0010, 0x0010, 1)) // WM_CLOSE, PM_REMOVE
            RequestClose();
        return closeRequested;
    }

    private static void RequestClose()
    {
        closeRequested = true;
        if (pumpingMessages)
            PostQuitMessage(0);
    }

    [DllImport("user32", ExactSpelling = true)] private static extern bool PeekMessageW(out Message message, nint hwnd, uint min, uint max, uint mode);
    public const int RemountAfterShellRestart = 4;

    public static int Run(Func<nint, IDisposable?>? onMounted = null)
    {
        closeRequested = false;
        pumpingMessages = false;
        Layer? target = Locate();
        if (target is not Layer layer || !GetClientRect(layer.Parent, out Rect bounds) ||
            bounds.Right <= 0 || bounds.Bottom <= 0)
            return 3;

        nint module = GetModuleHandleW(null);
        fixed (char* className = WindowClass)
        {
            WindowClassEx wc = new() { Size = (uint)sizeof(WindowClassEx), Module = module,
                Procedure = &WindowProc, Name = className };
            if (RegisterClassExW(ref wc) == 0)
                return 3;
            nint hwnd = CreateWindowExW(ToolLayeredTransparent, WindowClass, "DeskKit", WsChild,
                0, 0, bounds.Right, bounds.Bottom, layer.Parent, 0, module, 0);
            try
            {
                if (hwnd == 0 || Locate() != target || !SetLayeredWindowAttributes(hwnd, 0, 0, 2) ||
                    !SetWindowPos(hwnd, layer.Icons, 0, 0, bounds.Right, bounds.Bottom, 0x0050) ||
                    GetParent(hwnd) != layer.Parent || !Above(layer.Icons, hwnd) ||
                    (layer.Wallpaper != 0 && !Above(hwnd, layer.Wallpaper)))
                    return closeRequested ? 0 : 3;
                if (closeRequested)
                    return 0;
                _invalidLayerSince = 0;
                Volatile.Write(ref mountedWindow, hwnd);
                _below = layer.Wallpaper == 0 ? 1 : layer.Icons;
                _observer = CreateWindowExW(0x80, WindowClass, "DeskKit.Display", 0x80000000,
                    0, 0, 0, 0, 0, 0, module, 0);
                if (_observer == 0)
                    return 3;
                _icons = layer.Icons;
                _iconList = layer.IconList;
                _wallpaper = layer.Wallpaper;
                _childInputAboveIcons = NativeIconListHidden();
                if (SetTimer(_observer, 1, 250, 0) == 0)
                    return 3;
                if (CheckForClose())
                    return 0;
                using var mounted = onMounted?.Invoke(hwnd);
                if (CheckForClose())
                    return 0;
                pumpingMessages = true;
                int status;
                Message message;
                while ((status = GetMessageW(out message, 0, 0, 0)) > 0)
                {
                    TranslateMessage(ref message);
                    DispatchMessageW(ref message);
                }
                pumpingMessages = false;
                if (status < 0)
                    return 3;
                if ((int)message.WParam == RemountAfterShellRestart)
                {
                    // The old child belonged to the previous shell. Allow its replacement
                    // to create the icon view before releasing this mount's recovery lease.
                    for (int attempt = 0; attempt < 50; attempt++)
                    {
                        if (Locate().HasValue)
                            return RemountAfterShellRestart;
                        Thread.Sleep(100);
                    }
                    return 3;
                }
                return (int)message.WParam;
            }
            finally
            {
                pumpingMessages = false;
                Volatile.Write(ref mountedWindow, 0);
                if (_observer != 0)
                    DestroyWindow(_observer);
                _observer = 0;
                if (hwnd != 0 && IsWindow(hwnd))
                    DestroyWindow(hwnd);
                UnregisterClassW(WindowClass, module);
            }
        }
    }

    private static bool _changingParent, closeRequested, pumpingMessages;
    private static long _invalidLayerSince;
    private static nint _observer, _below, _icons, _iconList, _wallpaper;
    private static bool _childInputAboveIcons;

    private static readonly List<nint> DesktopWindows = [];

    public static void AttachDesktopWindow(nint window)
    {
        if (!UpdateDesktopWindowParent(window))
            throw new InvalidOperationException("无法把窗口附着到桌面图标层下方。");
        DesktopWindows.Add(window);
    }

    public static void DetachDesktopWindow(nint window) => DesktopWindows.Remove(window);

    private static bool UpdateDesktopWindowParent(nint window)
    {
        const uint KeepSizeAndActivation = 0x11; // SWP_NOSIZE | SWP_NOACTIVATE.
        nint layer = GetParent(mountedWindow);
        if (layer == 0)
            return false;
        bool reparenting = GetParent(window) != layer;
        Point origin = default;
        if (reparenting)
        {
            if (!GetWindowRect(window, out Rect bounds))
                return false;
            origin = new() { X = bounds.Left, Y = bounds.Top };
            if (!ScreenToClient(layer, ref origin))
                return false;
            SetParent(window, layer);
            if (GetParent(window) != layer)
                return false;
        }

        bool placed = _childInputAboveIcons ? Above(window, _icons) :
            Above(_icons, window) && Above(window, mountedWindow);
        if (placed)
            return !reparenting || SetWindowPos(window, 0, origin.X, origin.Y, 0, 0, KeepSizeAndActivation | 4);

        // Explorer's empty DefView still receives mouse input. Put only our own
        // interactive children directly ahead of it while its actual icon list is hidden.
        nint after = _childInputAboveIcons ? GetWindow(_icons, 3) : _icons; // GW_HWNDPREV, or HWND_TOP.
        return SetWindowPos(window, after, origin.X, origin.Y, 0, 0, KeepSizeAndActivation | (reparenting ? 0u : 2u));
    }

    private static bool NativeIconListHidden()
    {
        const int Visible = 0x10000000;
        int style = GetWindowLongW(_iconList, -16); // GWL_STYLE; ancestor visibility can change on Win+D.
        return style != 0 && (style & Visible) == 0;
    }

    public static void RefreshDesktopInput()
    {
        bool hidden = NativeIconListHidden();
        if (hidden == _childInputAboveIcons)
            return;
        _childInputAboveIcons = hidden;
        RefreshDesktopWindows(false);
    }

    private static void RefreshDesktopWindows(bool themeChanged)
    {
        foreach (nint window in DesktopWindows)
        {
            if (!UpdateDesktopWindowParent(window))
                PostQuitMessage(3);
            if (themeChanged)
                PostMessageW(window, 0x001A, 0, 0); // WM_SETTINGCHANGE
        }
    }

    [DllImport("user32")] private static extern bool ScreenToClient(nint hwnd, ref Point point);
    [DllImport("user32", ExactSpelling = true)] private static extern bool PostMessageW(nint hwnd, uint message, nuint wparam, nint lparam);

    private static void CheckParent()
    {
        if (mountedWindow == 0)
            return;
        nint parent = GetParent(mountedWindow);
        if (parent != 0 && GetParent(_icons) == parent && GetParent(_iconList) == _icons)
        {
            _invalidLayerSince = 0;
            if (!FitsParent(parent) || !Above(_icons, mountedWindow) ||
                (_wallpaper != 0 && IsWindow(_wallpaper) && !Above(mountedWindow, _wallpaper)))
                ResizeToParent();
            else
                RefreshDesktopInput();
            return;
        }
        if (Locate() is not Layer target)
        {
            if (_invalidLayerSince == 0)
                _invalidLayerSince = Environment.TickCount64;
            else if (Environment.TickCount64 - _invalidLayerSince > 5000)
                PostQuitMessage(3);
            return;
        }
        _invalidLayerSince = 0;
        _below = target.Wallpaper == 0 ? 1 : target.Icons;
        _wallpaper = target.Wallpaper;
        _iconList = target.IconList;
        if (GetParent(mountedWindow) == target.Parent)
        {
            _icons = target.Icons;
            ResizeToParent();
            return;
        }
        _changingParent = true;
        SetParent(mountedWindow, target.Parent);
        _changingParent = false;

        if (GetParent(mountedWindow) != target.Parent)
        {
            PostQuitMessage(3);
            return;
        }
        _icons = target.Icons;
        ResizeToParent();
    }

    [DllImport("user32")] private static extern nuint SetTimer(nint hwnd, nuint id, uint period, nint callback);
    [DllImport("user32", SetLastError = true)] private static extern nint SetParent(nint hwnd, nint parent);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPosition
    {
        public nint Window, After;
        public int X, Y, Width, Height;
        public uint Flags;
    }

    private static bool FitsParent(nint parent)
    {
        Point origin = default;
        return GetClientRect(parent, out Rect bounds) &&
            GetWindowRect(mountedWindow, out Rect window) && bounds.Right > 0 && bounds.Bottom > 0 &&
            ClientToScreen(parent, ref origin) && window.Left == origin.X && window.Top == origin.Y &&
            window.Right - window.Left == bounds.Right && window.Bottom - window.Top == bounds.Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("user32")] private static extern bool ClientToScreen(nint hwnd, ref Point point);
    [DllImport("user32")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);

    private static void ResizeToParent()
    {
        _childInputAboveIcons = NativeIconListHidden();
        nint parent = GetParent(mountedWindow);
        if (parent != 0 && GetClientRect(parent, out Rect rect) && rect.Right > 0 && rect.Bottom > 0)
            SetWindowPos(mountedWindow, _below, 0, 0, rect.Right, rect.Bottom, 0x10);
        RefreshDesktopWindows(false);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WindowProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        if (hwnd == _observer && message == 0x0113) // WM_TIMER
            CheckParent();
        if (hwnd == mountedWindow && !closeRequested && !_changingParent && message == 0x46) // WM_WINDOWPOSCHANGING
        {
            WindowPosition* position = (WindowPosition*)lParam;
            position->After = _below;
            position->Flags &= ~(0x4u | 0x80u); // SWP_NOZORDER | SWP_HIDEWINDOW
        }
        if ((hwnd == mountedWindow && message is 0x02E0 or 0x02E3) || // DPI changed / after parent
            (hwnd == _observer && message is 0x007E or 0x001A)) // display / settings changed
        {
            ResizeToParent();
            if (hwnd == _observer && message == 0x001A)
                RefreshDesktopWindows(true);
        }
        if (hwnd != _observer && message == 0x10)
        {
            RequestClose();
            return 0;
        }
        if (hwnd == mountedWindow && message == 2)
        {
            Volatile.Write(ref mountedWindow, 0);
            if (pumpingMessages)
                PostQuitMessage(closeRequested ? 0 : RemountAfterShellRestart);
        }
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClassEx
    {
        public uint Size, Style;
        public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> Procedure;
        public int ClassExtra, WindowExtra;
        public nint Module, Icon, Cursor, Background, Menu;
        public char* Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [DllImport("user32")] private static extern bool InvalidateRect(nint hwnd, nint region, bool erase);
    [DllImport("user32")] private static extern nint GetShellWindow();
    [DllImport("user32")] private static extern nint GetParent(nint hwnd);
    [DllImport("user32")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint FindWindowExW(nint parent, nint after, string? name, string? title);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetClassNameW(nint hwnd, char* buffer, int count);
    [DllImport("user32")] private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true)] private static extern ushort RegisterClassExW(ref WindowClassEx wc);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool UnregisterClassW(string name, nint module);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint CreateWindowExW(uint ex, string name, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint param);
    [DllImport("user32")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32")] private static extern bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetMessageW(out Message message, nint hwnd, uint min, uint max);
    [DllImport("user32")] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DispatchMessageW(ref Message message);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DefWindowProcW(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("user32")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32")] private static extern void PostQuitMessage(int code);
}
