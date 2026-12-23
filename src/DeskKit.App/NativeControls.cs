using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

// Only the surface is customized. Windows owns focus, UI Automation, editing and commands.
internal static unsafe partial class NativeControls
{
    // COLORREF (BGR), see DESIGN.md.
    private const uint Ink = 0x37291F, Muted = 0x8B7464, White = 0xFFFFFF, Line = 0xE1D5CB,
        StrongLine = 0xB8A394, Hover = 0xF9F5F1, Pressed = 0xF0E8E2, Disabled = 0xF6F4F3,
        Accent = 0xEB6325, AccentHover = 0xD84E1D, AccentPressed = 0xAF401E;
    private const nuint Secondary = 1, Primary = 2, Check = 3, Edit = 4, Combo = 5, Editable = 6, Hot = 16;
    private const nuint StyleId = 0x444B;

    // ANTIALIASED_QUALITY keeps glyph edges neutral on scaled and remote displays.
    internal static nint CreateUiFont(int height, int weight = 400) =>
        CreateFontW(-height, 0, 0, 0, weight, 0, 0, 0, 1, 0, 0, 4, 0, "Microsoft YaHei UI");

    internal static void SetChildFont(nint dialog, nint font)
    {
        for (nint child = GetWindow(dialog, 5); child != 0; child = GetWindow(child, 2))
            SendMessageW(child, 0x30, (nuint)font, 0);
    }

    internal static void Attach(nint dialog, bool emphasizeDefault = true)
    {
        // Direct children only. A combo's internal edit must not acquire a second frame.
        for (nint child = GetWindow(dialog, 5); child != 0; child = GetWindow(child, 2))
            AttachControl(child, emphasizeDefault);
    }

    internal static void AttachControl(nint hwnd, bool emphasizeDefault = true)
    {
        char* name = stackalloc char[32];
        int count = GetClassNameW(hwnd, name, 32);
        var type = new ReadOnlySpan<char>(name, count);
        int style = GetWindowLongW(hwnd, -16);
        if (type.Equals("msctls_trackbar32", StringComparison.OrdinalIgnoreCase))
        {
            AttachSlider(hwnd);
            return;
        }
        if (type.Equals("ListBox", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("Edit", StringComparison.OrdinalIgnoreCase))
            AttachScrollbar(hwnd);
        nuint kind = 0;
        if (type.Equals("Button", StringComparison.OrdinalIgnoreCase))
            kind = (style & 15) switch { 0 => Secondary, 1 => emphasizeDefault ? Primary : Secondary, 3 => Check, _ => 0 };
        else if (type.Equals("Edit", StringComparison.OrdinalIgnoreCase) &&
                 (GetWindowLongW(hwnd, -20) & 0x200) != 0) // WS_EX_CLIENTEDGE, not borderless reading surfaces
            kind = Edit;
        else if (type.Equals("ComboBox", StringComparison.OrdinalIgnoreCase) && (style & 0x20) == 0)
            kind = (style & 3) switch { 2 => Editable, 3 => Combo, _ => 0 };
        if (kind == 0 || !SetWindowSubclass(hwnd, &ControlProc, StyleId, kind)) return;
        if (kind == Edit) SizeEdit(hwnd);
        else if (kind is Combo or Editable && (style & 0x10) != 0) AttachRows(hwnd, true);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PaintState
    {
        public nint Dc;
        public int Erase;
        public Rect Bounds;
        public int Restore, IncUpdate;
        public fixed byte Reserved[32];
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Tracking { public uint Size, Flags; public nint Window; public uint Time; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Contrast { public uint Size, Flags; public nint Scheme; }
    private static bool SystemDrawing()
    {
        var value = new Contrast { Size = (uint)sizeof(Contrast) };
        return !SystemParametersInfoW(0x42, value.Size, ref value, 0) || (value.Flags & 1) != 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ControlProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint data)
    {
        if (msg == 0x82) // WM_NCDESTROY
        {
            RemoveWindowSubclass(hwnd, &ControlProc, id);
            return DefSubclassProc(hwnd, msg, wp, lp);
        }
        nuint kind = data & ~Hot;
        bool hot = (data & Hot) != 0;
        if (msg == 0x200 && !hot)
        {
            var track = new Tracking { Size = (uint)sizeof(Tracking), Window = hwnd, Flags = 2 };
            if (TrackMouseEvent(ref track))
            {
                SetWindowSubclass(hwnd, &ControlProc, id, data | Hot);
                Refresh(hwnd, kind);
            }
        }
        else if (msg == 0x2A3 && hot)
        {
            SetWindowSubclass(hwnd, &ControlProc, id, kind);
            Refresh(hwnd, kind);
        }
        else if (kind == Edit && msg == 0x83 && (GetWindowLongW(hwnd, -16) & 4) == 0 && !SystemDrawing())
        {
            nint result = DefSubclassProc(hwnd, msg, wp, lp);
            // Both forms of WM_NCCALCSIZE start with the new client rectangle.
            Rect* area = (Rect*)lp;
            int extra = Math.Max(0, area->Bottom - area->Top - Dip(17, (int)GetDpiForWindow(hwnd)));
            area->Top += extra / 2;
            return result;
        }
        else if (kind == Edit && msg == 0x85) // Preserve native scroll bars.
        {
            nint result = DefSubclassProc(hwnd, msg, wp, lp);
            if (!SystemDrawing()) FrameEdit(hwnd, hot);
            return result;
        }
        else if (kind != Edit && (msg is 0xF or 0x318) && !SystemDrawing())
        {
            PaintState paint = default; // WM_PRINTCLIENT supplies its own DC.
            nint dc = msg == 0xF ? BeginPaint(hwnd, &paint) : (nint)wp;
            if (dc != 0)
            {
                int saved = SaveDC(dc);
                GetClientRect(hwnd, out Rect rect);
                int dpi = (int)GetDpiForWindow(hwnd);
                if (kind == Editable) ExcludeEditor(hwnd, dc);
                nint background = SendMessageW(GetParent(hwnd), 0x135, (nuint)dc, hwnd);
                FillRect(dc, in rect, background != 0 ? background : GetSysColorBrush(15));
                if (kind is Combo or Editable)
                    PaintCombo(hwnd, dc, rect, dpi, hot, kind == Editable);
                else
                    PaintButton(hwnd, dc, rect, dpi, hot, kind == Primary, kind == Check);
                RestoreDC(dc, saved);
            }
            if (msg == 0xF) EndPaint(hwnd, &paint);
            return 0;
        }
        nint answer = DefSubclassProc(hwnd, msg, wp, lp);
        // Focus, enable, UI cues, font, theme and DPI. Never synthesize a click or a selection.
        if (msg is 7 or 8 or 10 or 0x128 or 0x30 or 0x31A or 0x1A or 0x2E3 ||
            kind != Edit && msg is 12 or 0xF1 or 0xF3 or 0xF4 or 0x14E or 0x14F or 0x201 or 0x202 or 0x101 or 0x100 or 0x215)
        {
            if (kind == Edit && (msg is 0x30 or 0x1A or 0x2E3)) SizeEdit(hwnd);
            Refresh(hwnd, kind);
        }
        return answer;
    }

    private static void Refresh(nint hwnd, nuint kind) =>
        RedrawWindow(hwnd, 0, 0, kind == Edit ? 0x401u : 1u); // RDW_INVALIDATE, RDW_FRAME

    private static int Dip(int value, int dpi) => (value * dpi + 48) / 96;

    private static void Box(nint dc, Rect rect, int radius, uint fill, uint stroke, int border = 1)
    {
        // With NULL_PEN GDI also excludes the last row/column of the requested fill.
        rect.Right++;
        rect.Bottom++;
        nint oldPen = SelectObject(dc, GetStockObject(8)); // NULL_PEN
        nint oldBrush = SelectObject(dc, GetStockObject(18)); // DC_BRUSH
        SetDCBrushColor(dc, stroke);
        RoundRect(dc, rect.Left, rect.Top, rect.Right, rect.Bottom, radius * 2, radius * 2);
        if (stroke != fill)
        {
            SetDCBrushColor(dc, fill);
            int inner = Math.Max(1, radius - border) * 2;
            RoundRect(dc, rect.Left + border, rect.Top + border, rect.Right - border, rect.Bottom - border, inner, inner);
        }
        SelectObject(dc, oldBrush);
        SelectObject(dc, oldPen);
    }

    private static void Label(nint hwnd, nint dc, Rect rect, uint color, bool center)
    {
        char* text = stackalloc char[512];
        int length = GetWindowTextW(hwnd, text, 512);
        SelectObject(dc, SendMessageW(hwnd, 0x31, 0, 0));
        SetTextColor(dc, color);
        SetBkMode(dc, 1);
        DrawTextW(dc, text, length, ref rect, 0x8824u | (center ? 1u : 0u)); // single line, no prefix, ellipsis
    }
    private static void Focus(nint dc, Rect rect) => DrawFocusRect(dc, in rect);

    private static void SizeEdit(nint hwnd)
    {
        // The OS reserves the non-client edge. Extra margins live inside the text area.
        GetClientRect(hwnd, out Rect rect);
        int dpi = (int)GetDpiForWindow(hwnd);
        int pad = SystemDrawing() ? -1 : Dip(rect.Right < Dip(80, dpi) ? 3 : 6, dpi);
        SendMessageW(hwnd, 0xD3, 3, (pad & 0xffff) | (pad << 16)); // EM_SETMARGINS
        SetWindowPos(hwnd, 0, 0, 0, 0, 0, 0x37); // recalculate the frame, preserve position and z-order
    }

    private static void FrameEdit(nint hwnd, bool hot)
    {
        if (!GetWindowRect(hwnd, out Rect bounds)) return;
        nint dc = GetWindowDC(hwnd);
        if (dc == 0) return;
        int saved = SaveDC(dc);
        int dpi = (int)GetDpiForWindow(hwnd);
        bool focused = GetFocus() == hwnd, enabled = IsWindowEnabled(hwnd);
        var rect = new Rect { Right = bounds.Right - bounds.Left, Bottom = bounds.Bottom - bounds.Top };
        // Limit all paint to the border. Native selection, caret, client and scrollbar are untouched.
        int edge = GetSystemMetricsForDpi(45, (uint)dpi); // SM_CXEDGE
        GetClientRect(hwnd, out Rect client);
        MapWindowPoints(hwnd, 0, ref client, 2);
        ExcludeClipRect(dc, edge, client.Top - bounds.Top, rect.Right - edge, rect.Bottom - edge);
        nint background = SendMessageW(GetParent(hwnd), 0x136, (nuint)dc, hwnd);
        FillRect(dc, in rect, background != 0 ? background : GetSysColorBrush(15));
        Box(dc, rect, Dip(6, dpi), enabled ? White : Disabled,
            focused ? Accent : hot && enabled ? StrongLine : Line, focused ? 2 : 1);
        RestoreDC(dc, saved);
        ReleaseDC(hwnd, dc);
    }

    private static void ExcludeEditor(nint hwnd, nint dc)
    {
        nint edit = GetWindow(hwnd, 5);
        if (edit == 0 || !GetWindowRect(edit, out Rect bounds)) return;
        MapWindowPoints(0, hwnd, ref bounds, 2);
        ExcludeClipRect(dc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    private static void PaintCombo(nint hwnd, nint dc, Rect rect, int dpi, bool hot, bool editable)
    {
        bool enabled = IsWindowEnabled(hwnd);
        bool open = SendMessageW(hwnd, 0x157, 0, 0) != 0; // CB_GETDROPPEDSTATE
        bool focused = open || GetFocus() == hwnd || editable && GetFocus() == GetWindow(hwnd, 5);
        Box(dc, rect, Dip(6, dpi), enabled ? White : Disabled,
            focused ? Accent : hot && enabled ? StrongLine : Line, focused ? 2 : 1);
        bool narrow = rect.Right < Dip(90, dpi);
        int x = rect.Right - Dip(narrow ? 10 : 14, dpi), y = rect.Bottom / 2;
        if (!editable)
        {
            rect.Left += Dip(narrow ? 5 : 8, dpi);
            rect.Right = x - Dip(7, dpi);
            Label(hwnd, dc, rect, enabled ? Ink : Muted, false);
        }
        int half = Dip(4, dpi);
        int direction = open ? -1 : 1;
        nint pen = CreatePen(0, Math.Max(1, Dip(1, dpi)), enabled ? Ink : Muted);
        nint old = SelectObject(dc, pen);
        MoveToEx(dc, x - half, y - direction * (half / 2), 0);
        LineTo(dc, x, y + direction * (half / 2));
        LineTo(dc, x + half, y - direction * (half / 2));
        SelectObject(dc, old);
        DeleteObject(pen);
    }

    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetClassNameW(nint hwnd, char* name, int count);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32", ExactSpelling = true)] private static extern bool SystemParametersInfoW(uint action, uint size, ref Contrast value, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern bool TrackMouseEvent(ref Tracking value);
    [DllImport("user32", ExactSpelling = true)] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetFocus();
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetParent(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern bool RedrawWindow(nint hwnd, nint rect, nint region, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern nint BeginPaint(nint hwnd, PaintState* paint);
    [DllImport("user32", ExactSpelling = true)] private static extern bool EndPaint(nint hwnd, PaintState* paint);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32", ExactSpelling = true)] private static extern int MapWindowPoints(nint from, nint to, ref Rect points, uint count);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetSystemMetricsForDpi(int metric, uint dpi);
    [DllImport("user32", ExactSpelling = true)] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowDC(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetSysColorBrush(int color);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint hwnd, char* text, int count);
    [DllImport("user32", ExactSpelling = true)] private static extern int DrawTextW(nint dc, char* text, int length, ref Rect rect, uint format);
    [DllImport("user32", ExactSpelling = true)] private static extern bool DrawFocusRect(nint dc, in Rect rect);
    [DllImport("user32", ExactSpelling = true)] private static extern int FillRect(nint dc, in Rect rect, nint brush);
    [DllImport("gdi32", ExactSpelling = true)] private static extern int SaveDC(nint dc);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool RestoreDC(nint dc, int saved);
    [DllImport("gdi32", ExactSpelling = true)] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32", ExactSpelling = true)] private static extern nint GetStockObject(int index);
    [DllImport("gdi32", ExactSpelling = true)] private static extern uint SetDCBrushColor(nint dc, uint color);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool RoundRect(nint dc, int l, int t, int r, int b, int width, int height);
    [DllImport("gdi32", ExactSpelling = true)] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32", ExactSpelling = true)] private static extern int SetBkMode(nint dc, int mode);
    [DllImport("gdi32", ExactSpelling = true)] private static extern int ExcludeClipRect(nint dc, int l, int t, int r, int b);
    [DllImport("gdi32", ExactSpelling = true)] private static extern nint CreatePen(int style, int width, uint color);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool MoveToEx(nint dc, int x, int y, nint previous);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool LineTo(nint dc, int x, int y);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool DeleteObject(nint obj);
    [DllImport("comctl32", ExactSpelling = true)] private static extern bool SetWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)] private static extern bool RemoveWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id);
    [DllImport("comctl32", ExactSpelling = true)] private static extern nint DefSubclassProc(nint hwnd, uint msg, nuint wp, nint lp);
}
