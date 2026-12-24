using System.Drawing;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class DailyEggCard
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Paint { public nint Dc; public int Erase; public Rect Bounds; public int Restore, IncUpdate; public fixed byte Reserved[32]; }

    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowExW(uint ex, string type, string name, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint param);
    [DllImport("comctl32", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id, nuint data);
    [DllImport("comctl32")] private static extern nint DefSubclassProc(nint hwnd, uint msg, nuint wp, nint lp);
    [DllImport("dwmapi")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, int* value, int size);
    [DllImport("user32")] private static extern bool ScreenToClient(nint hwnd, ref Point cursor);
    [DllImport("user32")] private static extern bool GetCursorPos(out Point cursor);
    [DllImport("user32")] private static extern nint LoadCursorW(nint instance, nint resource);
    [DllImport("user32")] private static extern nint SetCursor(nint cursor);
    [DllImport("user32")] private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32")] private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32")] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32")] private static extern nint SetFocus(nint hwnd);
    [DllImport("user32")] private static extern nint GetFocus();
    [DllImport("user32")] private static extern short GetKeyState(int key);
    [DllImport("user32")] private static extern bool InvalidateRect(nint hwnd, nint rect, bool erase);
    [DllImport("user32")] private static extern nint BeginPaint(nint hwnd, out Paint paint);
    [DllImport("user32")] private static extern bool EndPaint(nint hwnd, ref Paint paint);
    [DllImport("user32")] private static extern nuint SetTimer(nint hwnd, nuint id, uint ms, nint callback);
    [DllImport("user32")] private static extern bool KillTimer(nint hwnd, nuint id);
    [DllImport("user32")] private static extern bool OpenClipboard(nint hwnd);
    [DllImport("user32")] private static extern bool EmptyClipboard();
    [DllImport("user32")] private static extern bool CloseClipboard();
    [DllImport("user32")] private static extern nint SetClipboardData(uint format, nint memory);
    [DllImport("kernel32")] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32")] private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32")] private static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32")] private static extern nint GlobalFree(nint memory);
}
