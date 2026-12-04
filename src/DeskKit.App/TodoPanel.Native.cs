using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class TodoPanel
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct DrawItem
    {
        public uint Type, Id, Index, Action, State;
        public nint Control, Dc;
        public Rect Bounds;
        public nuint Data;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint GetModuleHandleW(string? name);

    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateDialogIndirectParamW(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint data);

    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint data);

    [DllImport("user32")] private static extern bool EndDialog(nint window, nint result);
    [DllImport("user32")] private static extern bool EnableWindow(nint window, bool enabled);
    [DllImport("user32")] private static extern nint GetNextDlgTabItem(nint dialog, nint control, bool previous);
    [DllImport("user32")] private static extern short GetKeyState(int key);

    [DllImport("user32", ExactSpelling = true)] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32")] private static extern nint GetDlgItem(nint window, int id);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32")] private static extern bool GetClientRect(nint window, out Rect bounds);
    [DllImport("user32")] private static extern bool MoveWindow(nint window, int x, int y, int width, int height, bool paint);
    [DllImport("user32")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] private static extern nint SetFocus(nint window);
    [DllImport("user32")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32")] private static extern bool InvalidateRect(nint window, nint bounds, bool erase);
    [DllImport("user32")] private static extern bool DrawFocusRect(nint dc, in Rect bounds);
    [DllImport("user32")] private static extern int FillRect(nint dc, in Rect bounds, nint brush);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint SendText(nint window, uint message, nuint wParam, string text);

    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextLengthW(nint window);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint window, char* buffer, int capacity);

    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool SetWindowTextW(nint window, string text);

    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int DrawTextW(nint dc, string text, int length, ref Rect bounds, uint format);

    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint window, string text, string caption, uint type);

    [DllImport("comctl32", ExactSpelling = true)]
    private static extern bool SetWindowSubclass(nint window,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> procedure, nuint id, nint reference);

    [DllImport("comctl32", ExactSpelling = true)]
    private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
}
