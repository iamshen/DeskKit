using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Class
    {
        public uint Size, Style;
        public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> Procedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background, Menu;
        public char* Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Paint { public nint Dc; public int Erase; public Rect Bounds; public int Restore, IncUpdate; public fixed byte Reserved[32]; }

    [StructLayout(LayoutKind.Sequential)]
    private struct DrawItem
    {
        public uint Type, Id, Index, Action, State;
        public nint Control, Dc;
        public Rect Bounds;
        public nuint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, Bits;
        public uint Compression, ImageSize;
        public int XPels, YPels;
        public uint Colors, Important;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true)] private static extern nint LoadCursorW(nint module, nint name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)] private static extern ushort RegisterClassExW(ref Class cls);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool UnregisterClassW(string name, nint module);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowExW(uint ex, string type, string title, uint style, int x, int y, int width, int height,
        nint parent, nint id, nint module, nint param);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DefWindowProcW(nint window, uint message, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] private static extern nint SetFocus(nint window);
    [DllImport("user32")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32")] private static extern bool MoveWindow(nint window, int x, int y, int width, int height, bool repaint);
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32")] private static extern bool GetClientRect(nint window, out Rect bounds);
    [DllImport("user32")] private static extern bool GetWindowRect(nint window, out Rect bounds);
    [DllImport("user32")] private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [DllImport("user32")] private static extern bool InvalidateRect(nint window, nint bounds, bool erase);
    [DllImport("user32")] private static extern nint BeginPaint(nint window, out Paint paint);
    [DllImport("user32")] private static extern bool EndPaint(nint window, in Paint paint);
    [DllImport("user32")] private static extern int FillRect(nint dc, in Rect bounds, nint brush);
    [DllImport("user32")] private static extern bool DrawFocusRect(nint dc, in Rect bounds);
    [DllImport("user32")] private static extern nuint SetTimer(nint window, nuint id, uint delay, nint procedure);
    [DllImport("user32")] private static extern bool KillTimer(nint window, nuint id);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextLengthW(nint window);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint window, char* buffer, int size);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool SetWindowTextW(nint window, string title);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int DrawTextW(nint dc, string text, int length, ref Rect bounds, uint format);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint window, string message, string title, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint msg, nuint wp, nint lp);
    [DllImport("user32")] private static extern short GetKeyState(int key);
    [DllImport("gdi32")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern uint SetBkColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern int SetBkMode(nint dc, int mode);
    [DllImport("gdi32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateFontW(int height, int width, int escape, int orientation, int weight, uint italic, uint underline,
        uint strike, uint charset, uint output, uint clip, uint quality, uint pitch, string face);
    [DllImport("gdi32")]
    private static extern int StretchDIBits(nint dc, int x, int y, int width, int height, int sourceX, int sourceY,
        int sourceWidth, int sourceHeight, byte* bits, in BitmapInfo info, uint table, uint operation);
    [DllImport("comctl32", ExactSpelling = true)]
    private static extern bool SetWindowSubclass(nint window, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> procedure,
        nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)] private static extern nint DefSubclassProc(nint window, uint message, nuint wp, nint lp);
}
