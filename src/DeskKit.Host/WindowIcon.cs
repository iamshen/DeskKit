using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit;

public static unsafe class WindowIcon
{
    // User32 owns LR_SHARED icons. Never destroy a handle still used by a window class.
    public static readonly nint Large = Load(11); // SM_CXICON
    public static readonly nint Small = Load(49); // SM_CXSMICON

    private static nint Load(int metric)
    {
        int size = GetSystemMetrics(metric);
        return LoadImageW(GetModuleHandleW(0), 32512, 1, size, size, 0x8000);
    }

    public static void Apply(nint window)
    {
        const uint SetIcon = 0x80;
        if (Small != 0) SendMessageW(window, SetIcon, 0, Small);
        if (Large != 0) SendMessageW(window, SetIcon, 1, Large);
    }

    public static int Message(nint owner, string text, string caption, uint flags)
    {
        // MessageBox has no WM_INITDIALOG callback. Observe only the calling thread
        // while it creates this dialog, without replacing the warning or error glyph.
        nint hook = SetWindowsHookExW(5, &OnActivate, 0, GetCurrentThreadId()); // WH_CBT
        try { return MessageBoxW(owner, text, caption, flags); }
        finally { if (hook != 0) UnhookWindowsHookEx(hook); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OnActivate(int code, nint window, nint info)
    {
        if (code == 5 && GetClassLongW(window, -32) == 32770) // HCBT_ACTIVATE, dialog atom
            Apply(window);
        return CallNextHookEx(0, code, window, info);
    }

    [DllImport("kernel32", ExactSpelling = true)] private static extern nint GetModuleHandleW(nint name);
    [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
    [DllImport("user32")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32", ExactSpelling = true)] private static extern nint LoadImageW(nint module, nint id, uint type, int cx, int cy, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32", ExactSpelling = true)] private static extern uint GetClassLongW(nint window, int index);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetWindowsHookExW(int type, delegate* unmanaged[Stdcall]<int, nint, nint, nint> callback, nint module, uint thread);
    [DllImport("user32")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32")] private static extern nint CallNextHookEx(nint hook, int code, nint window, nint info);
    [DllImport("user32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint flags);
}
