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

    // TASKDIALOGCONFIG and TASKDIALOG_BUTTON use one-byte packing in CommCtrl.h.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct DialogButton
    {
        public int Id;
        public char* Label;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct DialogConfig
    {
        public uint Size;
        public nint Owner, Instance;
        public uint Flags, CommonButtons;
        public char* Title;
        public nint Icon;
        public char* Heading;
        public char* Content;
        public uint Count;
        public DialogButton* Buttons;
        public int DefaultButton;
        public uint RadioCount;
        public nint Radios;
        public int DefaultRadio;
        public nint Verification, Expanded, ExpandedLabel, CollapsedLabel, FooterIcon, Footer;
        public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint, int> Callback;
        public nint Data;
        public uint Width;
    }

    private const int WarningIcon = 0xffff, ErrorIcon = 0xfffe, InformationIcon = 0xfffd;

    // Only an explicit action is affirmative. Escape and close never approve it.
    public static bool Prompt(nint owner, string title, string heading, string content,
        string? action = null, bool warning = false, bool information = false, string? details = null)
    {
        const int Yes = 6;
        int icon = warning ? WarningIcon : information ? InformationIcon : 0;
        uint fallback = action != null ? (warning ? 0x134u : 0x124u) : warning ? 0x30u : 0x40u;
        return ShowPrompt(owner, title, heading, content, action, icon, details, fallback) == Yes && action != null;
    }

    private static int ShowPrompt(nint owner, string title, string heading, string content,
        string? action, int icon, string? details, uint fallback)
    {
        const int Yes = 6, No = 7;
        fixed (char* caption = title, instruction = heading, body = content, accept = action,
            cancel = "取消", expanded = details, expandLabel = "查看详情", collapseLabel = "隐藏详情")
        {
            DialogButton* buttons = stackalloc DialogButton[2];
            buttons[0] = new() { Id = Yes, Label = accept };
            buttons[1] = new() { Id = No, Label = cancel };
            DialogConfig config = new()
            {
                Size = (uint)sizeof(DialogConfig),
                Owner = owner,
                Flags = 8u | (owner != 0 ? 0x1000u : 0u), // Allow cancellation, position relative to owner.
                Title = caption,
                Heading = instruction,
                Content = body,
                Icon = icon,
                CommonButtons = action == null ? 1u : 0u,
                Buttons = action == null ? null : buttons,
                Count = action == null ? 0u : 2u,
                DefaultButton = action == null ? 1 : No,
                Expanded = (nint)expanded,
                // The expanded control text is the label shown while details are visible.
                ExpandedLabel = details == null ? 0 : (nint)collapseLabel,
                CollapsedLabel = details == null ? 0 : (nint)expandLabel,
                Callback = &OnPrompt
            };
            if (TaskDialogIndirect(&config, out int result, 0, 0) >= 0)
                return action == null ? 1 : result;
        }

        string text = $"{heading}\n\n{content}";
        if (details != null) text += $"\n\n{details}";
        if (action != null) text += $"\n\n是否{action}？";
        return LegacyMessage(owner, text, title, fallback);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int OnPrompt(nint hwnd, uint notification, nuint wp, nint lp, nint data)
    {
        if (notification == 0) Apply(hwnd); // TDN_CREATED
        return 0;
    }

    [DllImport("comctl32", ExactSpelling = true)]
    private static extern int TaskDialogIndirect(DialogConfig* config, out int selected, nint radio, nint verified);


    public static int Message(nint owner, string text, string caption, uint flags) => flags switch
    {
        0x10u => ShowPrompt(owner, "DeskKit", caption, text, null, ErrorIcon, null, flags),
        0x30u => ShowPrompt(owner, "DeskKit", caption, text, null, WarningIcon, null, flags),
        0x40u => ShowPrompt(owner, "DeskKit", caption, text, null, InformationIcon, null, flags),
        _ => LegacyMessage(owner, text, caption, flags)
    };

    private static int LegacyMessage(nint owner, string text, string caption, uint flags)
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
