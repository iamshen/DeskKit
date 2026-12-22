using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const int ReminderDetails = 201, ReminderBody = 200, ReminderAcknowledge = 1;
    private const uint ReminderRefreshDpi = 0x807B;
    private const int ReminderPadding = 12, ReminderBodyTop = 11, ReminderButtonGap = 7, ReminderButtonSize = 16;
    private const int ReminderButtonWidth = 46, ReminderBottom = 9, ReminderMaxLines = 7;
    private const int ReminderDetailsGap = 4, ReminderDetailsHeight = 11;
    private const int DialogUser = 16; // DWLP_USER on 64-bit Windows.

    private struct ReminderDialogState
    {
        public bool Sound;
        public nint BodyFont;
    }

    private bool ShowReminder(ReminderPrompt prompt, bool sound)
    {
        using var template = new NativeDialogTemplate($"DeskKit · {prompt.Title}", 236, 158, 3);
        const uint control = 0x50010000, readOnlyMultiline = 0x00200844;

        template.Item(ReminderPadding, ReminderBodyTop, 212, 98, ReminderBody, 0x81,
            prompt.Content, control | readOnlyMultiline);
        template.Item(ReminderPadding, 113, 212, ReminderDetailsHeight, ReminderDetails, 0x82, prompt.Details, 0x50000200);
        template.Item(178, 131, ReminderButtonWidth, ReminderButtonSize, ReminderAcknowledge, 0x80,
            "知道了", control | 1);

        ReminderDialogState state = new() { Sound = sound };
        try
        {
            fixed (byte* buffer = template.Bytes())
                return DialogBoxIndirectParamW(module, buffer, window, &ReminderProc, (nint)(&state)) == 1;
        }
        finally
        {
            if (state.BodyFont != 0) DeleteObject(state.BodyFont);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ReminderProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case 0x110: // WM_INITDIALOG
                WindowIcon.Apply(hwnd);
                NativeControls.Attach(hwnd);
                SetWindowLongPtrW(hwnd, DialogUser, lParam);
                FitReminder(hwnd, (ReminderDialogState*)lParam);
                SetFocus(GetDlgItem(hwnd, ReminderAcknowledge));
                if (((ReminderDialogState*)lParam)->Sound) MessageBeep(0x40);
                return 0;
            case 0x2E0: // WM_DPICHANGED: allow the dialog manager to scale its template first.
                PostMessageW(hwnd, ReminderRefreshDpi, 0, 0);
                break;
            case ReminderRefreshDpi:
                FitReminder(hwnd, (ReminderDialogState*)GetWindowLongPtrW(hwnd, DialogUser));
                return 1;
            case 0x136: // WM_CTLCOLORDLG
            case 0x138: // WM_CTLCOLORSTATIC (also read-only EDIT)
            case 0x135: // WM_CTLCOLORBTN
            case 0x133: // WM_CTLCOLOREDIT
                uint foreground = GetSysColor(8); // COLOR_WINDOWTEXT
                if (lParam == GetDlgItem(hwnd, ReminderDetails) && GetSysColor(5) == 0xffffff && foreground == 0)
                    foreground = 0x695443; // Secondary text on the standard white background.
                SetTextColor((nint)wParam, foreground);
                SetBkColor((nint)wParam, GetSysColor(5)); // COLOR_WINDOW
                return GetSysColorBrush(5);
            case 0x10: // WM_CLOSE
            case 0x111 when (ushort)wParam is ReminderAcknowledge or 2:
                EndDialog(hwnd, 1);
                return 1;
        }
        return 0;
    }

    private static void FitReminder(nint dialog, ReminderDialogState* state)
    {
        nint body = GetDlgItem(dialog, ReminderBody);
        if (state == null || body == 0) return;

        int dpi = Math.Max(96, (int)GetDpiForWindow(dialog));
        SetReminderFont(body, state, dpi, 600);

        // Reuse the current dialog font's DLU mapping and the edit's actual wrapped line metrics.
        var padding = new Rect { Left = ReminderPadding, Top = ReminderBodyTop, Bottom = ReminderButtonGap };
        var actions = new Rect { Left = ReminderButtonWidth, Top = ReminderButtonSize, Bottom = ReminderBottom };
        var measure = new Rect { Bottom = 98 };
        var details = new Rect { Top = ReminderDetailsGap, Bottom = ReminderDetailsHeight };
        if (!MapDialogRect(dialog, ref details)) return;
        if (!MapDialogRect(dialog, ref measure) || !MapDialogRect(dialog, ref padding) || !MapDialogRect(dialog, ref actions) ||
            !GetWindowRect(dialog, out var outer) || !GetClientRect(dialog, out var client)) return;

        int bodyWidth = client.Right - padding.Left * 2;
        SendMessageW(body, 0xD3, 3, 0); // EM_SETMARGINS: align with the detail label.
        ShowScrollBar(body, 1, false);
        SetWindowPos(body, 0, padding.Left, padding.Top, bodyWidth, measure.Bottom, 0x14);
        int lines = Math.Max(1, (int)SendMessageW(body, 0xBA, 0, 0)); // EM_GETLINECOUNT
        if (lines > 1)
        {
            // Keep paragraphs at reading weight and remeasure after the font change.
            SetReminderFont(body, state, dpi, 400);
            lines = Math.Max(1, (int)SendMessageW(body, 0xBA, 0, 0));
        }
        int lineHeight = ReminderLineHeight(body);
        if (lines > 1)
        {
            nint second = SendMessageW(body, 0xBB, 1, 0); // EM_LINEINDEX
            int firstY = (short)((int)SendMessageW(body, 0xD6, 0, 0) >> 16);
            int secondY = (short)((int)SendMessageW(body, 0xD6, (nuint)second, 0) >> 16);
            if (secondY > firstY) lineHeight = secondY - firstY;
        }

        bool overflow = lines > ReminderMaxLines;
        Rect formatting = default;
        SendMessageW(body, 0xB2, 0, (nint)(&formatting)); // EM_GETRECT
        int inset = Math.Max(2, 2 * formatting.Top + 1);
        int bodyHeight = Math.Min(lines, ReminderMaxLines) * lineHeight + inset;
        int detailsTop = padding.Top + bodyHeight + details.Top;
        int buttonTop = detailsTop + details.Bottom + padding.Bottom;
        int clientHeight = buttonTop + actions.Top + actions.Bottom;
        int newHeight = outer.Bottom - outer.Top - client.Bottom + clientHeight;
        SetWindowPos(dialog, 0, outer.Left, outer.Top + (outer.Bottom - outer.Top - newHeight) / 2,
            outer.Right - outer.Left, newHeight, 0x14);
        SetWindowPos(body, 0, padding.Left, padding.Top, bodyWidth, bodyHeight, 0x14);
        ShowScrollBar(body, 1, overflow);
        SetWindowPos(GetDlgItem(dialog, ReminderDetails), 0,
            padding.Left, detailsTop, bodyWidth, details.Bottom, 0x14);
        SetWindowPos(GetDlgItem(dialog, ReminderAcknowledge), 0,
            client.Right - padding.Left - actions.Left, buttonTop, actions.Left, actions.Top, 0x14);
    }

    private static void SetReminderFont(nint body, ReminderDialogState* state, int dpi, int weight)
    {
        nint font = CreateFontW(-(11 * dpi + 36) / 72, 0, 0, 0, weight, 0, 0, 0, 1,
            0, 0, 0, 0, "Microsoft YaHei UI");
        if (font != 0)
        {
            SendMessageW(body, 0x30, (nuint)font, 0); // WM_SETFONT
            if (state->BodyFont != 0) DeleteObject(state->BodyFont);
            state->BodyFont = font;
        }
    }

    private static int ReminderLineHeight(nint body)
    {
        nint dc = GetDC(body);
        nint font = SendMessageW(body, 0x31, 0, 0); // WM_GETFONT
        nint previous = SelectObject(dc, font);
        try
        {
            return GetTextMetricsW(dc, out var metrics) ? metrics.Height : 20;
        }
        finally
        {
            if (previous != 0) SelectObject(dc, previous);
            ReleaseDC(body, dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ReminderTextMetrics
    {
        public int Height, Ascent, Descent, InternalLeading, ExternalLeading, AverageWidth, MaxWidth,
            Weight, Overhang, DigitizedAspectX, DigitizedAspectY;
        public char FirstChar, LastChar, DefaultChar, BreakChar;
        public byte Italic, Underlined, StruckOut, PitchAndFamily, CharacterSet;
    }

    [DllImport("user32")] private static extern bool MapDialogRect(nint dialog, ref Rect rect);
    [DllImport("user32")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32")] private static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32")] private static extern bool ShowScrollBar(nint window, int bar, bool show);
    [DllImport("user32")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32")] private static extern bool MessageBeep(uint type);
    [DllImport("user32")] private static extern uint GetSysColor(int index);
    [DllImport("user32")] private static extern nint GetSysColorBrush(int index);
    [DllImport("user32")] private static extern nint GetDC(nint window);
    [DllImport("user32")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern uint SetBkColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool GetTextMetricsW(nint dc, out ReminderTextMetrics metrics);
    [DllImport("gdi32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(int height, int width, int escapement, int orientation,
        int weight, uint italic, uint underline, uint strikeout, uint charSet, uint outPrecision,
        uint clipPrecision, uint quality, uint pitchAndFamily, string faceName);
}
