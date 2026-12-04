using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Desktop;

public static unsafe partial class DesktopManager
{
    private const string WindowClass = "DeskKit.DesktopHost";
    private const uint WsChild = 0x40000000;
    private const uint ToolLayeredTransparent = 0x000800A0;
    private static bool closeRequested;
    private static bool pumpingMessages;

    private readonly record struct Layer(nint Parent, nint Icons, nint Wallpaper);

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
                if (result.HasValue || viewPid != explorer || GetParent(icons) != candidate ||
                    FindWindowExW(candidate, icons, "SHELLDLL_DefView", null) != 0 ||
                    FindWindowExW(icons, 0, "SysListView32", null) == 0)
                    return null;
                nint wallpaper = FindWindowExW(candidate, 0, "WorkerW", null);
                if (wallpaper != 0 && (!Above(icons, wallpaper) ||
                    FindWindowExW(candidate, wallpaper, "WorkerW", null) != 0))
                    return null;
                result = new(candidate, icons, wallpaper);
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

    public static int Run(Func<nint, IDisposable?>? onMounted = null)
    {
        closeRequested = false;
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

                Volatile.Write(ref mountedWindow, hwnd);
                if (CheckForClose())
                    return 0;

                using var mounted = onMounted?.Invoke(hwnd);
                if (CheckForClose())
                    return 0;

                pumpingMessages = true;
                try
                {
                    int status;
                    while ((status = GetMessageW(out Message message, 0, 0, 0)) > 0)
                    {
                        TranslateMessage(ref message);
                        DispatchMessageW(ref message);
                    }
                    return status == 0 ? 0 : 3;
                }
                finally
                {
                    pumpingMessages = false;
                }
            }
            finally
            {
                Volatile.Write(ref mountedWindow, 0);
                if (hwnd != 0 && IsWindow(hwnd))
                    DestroyWindow(hwnd);
                UnregisterClassW(WindowClass, module);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WindowProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        if (message == 0x0010) // WM_CLOSE
        {
            RequestClose();
            return 0;
        }

        if (message == 2) // WM_DESTROY
        {
            Volatile.Write(ref mountedWindow, 0);
            RequestClose();
        }
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static void RequestClose()
    {
        closeRequested = true;
        if (pumpingMessages)
            PostQuitMessage(0);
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
    [DllImport("user32")] private static extern bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetMessageW(out Message message, nint hwnd, uint min, uint max);
    [DllImport("user32", ExactSpelling = true)] private static extern bool PeekMessageW(out Message message, nint hwnd, uint min, uint max, uint mode);
    [DllImport("user32")] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DispatchMessageW(ref Message message);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DefWindowProcW(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("user32")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32")] private static extern void PostQuitMessage(int code);
}
