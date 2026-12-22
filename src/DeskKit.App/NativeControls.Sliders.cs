using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe partial class NativeControls
{
    internal static void AttachSlider(nint hwnd)
    {
        // The current self-owned sliders are horizontal, with no tick marks.
        // Let the native control draw other variants so their labels and ticks stay visible.
        if ((GetWindowLongW(hwnd, -16) & 0x12) == 0x10 &&
            SetWindowSubclass(hwnd, &SliderProc, StyleId, 0))
            RedrawWindow(hwnd, 0, 0, 1);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint SliderProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint data)
    {
        if (msg == 0x82) // WM_NCDESTROY
        {
            RemoveWindowSubclass(hwnd, &SliderProc, id);
            return DefSubclassProc(hwnd, msg, wp, lp);
        }

        bool hot = data == Hot;
        bool hoverChanged = false;
        if (msg == 0x200 && !hot) // WM_MOUSEMOVE
        {
            var track = new Tracking { Size = (uint)sizeof(Tracking), Window = hwnd, Flags = 2 };
            if (TrackMouseEvent(ref track))
                hoverChanged = SetWindowSubclass(hwnd, &SliderProc, id, Hot);
        }
        else if (msg == 0x2A3 && hot) // WM_MOUSELEAVE
            hoverChanged = SetWindowSubclass(hwnd, &SliderProc, id, 0);

        if ((msg is 0xF or 0x14 or 0x318) && !SystemDrawing())
        {
            if (msg == 0x14) return 1; // WM_ERASEBKGND: background is painted together with the rail.
            PaintState paint = default;
            nint dc = msg == 0xF ? BeginPaint(hwnd, &paint) : (nint)wp;
            if (dc != 0)
            {
                int saved = SaveDC(dc);
                PaintSlider(hwnd, dc, hot);
                RestoreDC(dc, saved);
            }
            if (msg == 0xF) EndPaint(hwnd, &paint);
            return 0;
        }

        nint answer = DefSubclassProc(hwnd, msg, wp, lp);
        // Moving the thumb may change a long segment of the track. Repaint the complete
        // control after native drag, keyboard, page-repeat and programmatic value changes.
        if (hoverChanged || msg == 0x200 && GetCapture() == hwnd ||
            msg is 5 or 7 or 8 or 10 or 0x15 or 0x1A or 0x100 or 0x101 or 0x113 or 0x128 or
                0x1F or 0x201 or 0x202 or 0x203 or 0x20A or 0x215 or 0x2E0 or 0x2E3 or 0x31A or
                0x405 or 0x406 or 0x407 or 0x408 or 0x41B or 0x422)
            RedrawWindow(hwnd, 0, 0, 1);
        return answer;
    }

    private static void PaintSlider(nint hwnd, nint dc, bool hot)
    {
        GetClientRect(hwnd, out Rect client);
        nint background = SendMessageW(GetParent(hwnd), 0x138, (nuint)dc, hwnd); // WM_CTLCOLORSTATIC
        FillRect(dc, in client, background != 0 ? background : GetSysColorBrush(15));

        Rect channel = default, thumb = default;
        SendMessageW(hwnd, 0x41A, 0, (nint)(&channel)); // TBM_GETCHANNELRECT
        SendMessageW(hwnd, 0x419, 0, (nint)(&thumb));   // TBM_GETTHUMBRECT
        int dpi = (int)GetDpiForWindow(hwnd);
        int x = (thumb.Left + thumb.Right) / 2, y = (thumb.Top + thumb.Bottom) / 2;
        int thickness = Dip(4, dpi);
        int diameter = Dip(14, dpi);
        bool enabled = IsWindowEnabled(hwnd);
        bool pressed = enabled && GetCapture() == hwnd;
        uint progress = enabled ? Accent : StrongLine;
        uint outline = !enabled ? StrongLine : pressed ? AccentPressed : hot ? AccentHover : Accent;

        var rail = new Rect
        {
            Left = channel.Left,
            Top = y - thickness / 2,
            Right = channel.Right,
            Bottom = y - thickness / 2 + thickness
        };
        if (rail.Right > rail.Left)
        {
            uint track = enabled ? Line : Pressed;
            Box(dc, rail, thickness / 2, track, track);
            rail.Right = Math.Min(x, rail.Right);
            if (rail.Right > rail.Left)
                Box(dc, rail, thickness / 2, progress, progress);
        }

        var circle = new Rect
        {
            Left = x - diameter / 2,
            Top = y - diameter / 2,
            Right = x - diameter / 2 + diameter,
            Bottom = y - diameter / 2 + diameter
        };
        Box(dc, circle, diameter / 2, !enabled ? Disabled : pressed ? AccentPressed : White,
            outline, Math.Max(1, Dip(2, dpi)));

        if (GetFocus() == hwnd && (SendMessageW(hwnd, 0x129, 0, 0) & 1) == 0) // WM_QUERYUISTATE
        {
            int inset = Dip(1, dpi);
            Focus(dc, new Rect
            {
                Left = inset, Top = inset,
                Right = client.Right - inset, Bottom = client.Bottom - inset
            });
        }
    }

    [DllImport("user32", ExactSpelling = true)] private static extern nint GetCapture();
}
