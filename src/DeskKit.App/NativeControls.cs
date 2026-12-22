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
    private const nuint Secondary = 1, Primary = 2, Check = 3, Hot = 16;
    private const nuint StyleId = 0x444B;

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
        nuint kind = 0;
        if (type.Equals("Button", StringComparison.OrdinalIgnoreCase))
            kind = (style & 15) switch { 0 => Secondary, 1 => emphasizeDefault ? Primary : Secondary, 3 => Check, _ => 0 };
        if (kind == 0 || !SetWindowSubclass(hwnd, &ControlProc, StyleId, kind)) return;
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
        else if ((msg is 0xF or 0x318) && !SystemDrawing())
        {
            PaintState paint = default; // WM_PRINTCLIENT supplies its own DC.
            nint dc = msg == 0xF ? BeginPaint(hwnd, &paint) : (nint)wp;
            if (dc != 0)
            {
                int saved = SaveDC(dc);
                GetClientRect(hwnd, out Rect rect);
                int dpi = (int)GetDpiForWindow(hwnd);
                nint background = SendMessageW(GetParent(hwnd), 0x135, (nuint)dc, hwnd);
                FillRect(dc, in rect, background != 0 ? background : GetSysColorBrush(15));
                PaintButton(hwnd, dc, rect, dpi, hot, kind == Primary, kind == Check);
                RestoreDC(dc, saved);
            }
            if (msg == 0xF) EndPaint(hwnd, &paint);
            return 0;
        }
        nint answer = DefSubclassProc(hwnd, msg, wp, lp);
        // Focus, enable, UI cues, font, theme and DPI. Never synthesize a click or a selection.
        if (msg is 7 or 8 or 10 or 0x128 or 0x30 or 0x31A or 0x1A or 0x2E3 ||
            msg is 12 or 0xF1 or 0xF3 or 0xF4 or 0x201 or 0x202 or 0x101 or 0x100 or 0x215)
        {
            Refresh(hwnd, kind);
        }
        return answer;
    }

    private static void Refresh(nint hwnd, nuint kind) =>
        RedrawWindow(hwnd, 0, 0, 1u); // RDW_INVALIDATE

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

    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetClassNameW(nint hwnd, char* name, int count);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32", ExactSpelling = true)] private static extern bool SystemParametersInfoW(uint action, uint size, ref Contrast value, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern bool TrackMouseEvent(ref Tracking value);
    [DllImport("user32", ExactSpelling = true)] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetFocus();
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetParent(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern bool RedrawWindow(nint hwnd, nint rect, nint region, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern nint BeginPaint(nint hwnd, PaintState* paint);
    [DllImport("user32", ExactSpelling = true)] private static extern bool EndPaint(nint hwnd, PaintState* paint);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32", ExactSpelling = true)] private static extern uint GetDpiForWindow(nint hwnd);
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
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool DeleteObject(nint obj);
    [DllImport("comctl32", ExactSpelling = true)] private static extern bool SetWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)] private static extern bool RemoveWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id);
    [DllImport("comctl32", ExactSpelling = true)] private static extern nint DefSubclassProc(nint hwnd, uint msg, nuint wp, nint lp);
}
