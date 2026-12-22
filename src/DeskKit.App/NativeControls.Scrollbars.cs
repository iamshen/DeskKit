using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe partial class NativeControls
{
    private const nuint ScrollbarStyleId = 0x444C;
    private const int VerticalScrollbar = 0x00200000; // WS_VSCROLL
    private const uint ScrollUnavailable = 1, ScrollPressed = 8, ScrollHidden = 0x18000; // STATE_SYSTEM_*

    [StructLayout(LayoutKind.Sequential)]
    private struct ScrollbarInfo
    {
        public uint Size;
        public Rect Bounds;
        public int LineButton, ThumbTop, ThumbBottom, Reserved;
        public fixed uint State[6];
    }

    internal static void AttachScrollbar(nint hwnd)
    {
        if (hwnd != 0 && SetWindowSubclass(hwnd, &ScrollbarProc, ScrollbarStyleId, 0))
            RedrawWindow(hwnd, 0, 0, 0x401); // RDW_INVALIDATE | RDW_FRAME
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ScrollbarProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint data)
    {
        if (msg == 0x82) // WM_NCDESTROY
        {
            RemoveWindowSubclass(hwnd, &ScrollbarProc, id);
            return DefSubclassProc(hwnd, msg, wp, lp);
        }

        // Windows owns the scroll range, hit tests and modal scrollbar tracking.
        nint result = DefSubclassProc(hwnd, msg, wp, lp);
        if (msg is 0x15 or 0x1A or 0x31A or 0x2E3) // System colors, setting, theme, DPI
        {
            RedrawWindow(hwnd, 0, 0, 0x401);
        }
        else if (msg == 0x317) // WM_PRINT with PRF_NONCLIENT
        {
            if ((lp & 2) != 0)
                PaintScrollbar(hwnd, (nint)wp);
        }
        else if (ScrollbarChanged(hwnd, msg, wp))
        {
            // Scroll operations can repaint the native non-client area synchronously.
            PaintScrollbar(hwnd, 0);
        }
        return result;
    }

    private static bool ScrollbarChanged(nint hwnd, uint msg, nuint wp) => msg switch
    {
        // WM_PAINT, WM_NCPAINT, WM_SETTEXT, WM_SETFONT, WM_ENABLE, WM_SIZE, WM_SHOWWINDOW,
        // WM_WINDOWPOSCHANGED, WM_STYLECHANGED, WM_SETREDRAW.
        0xF or 0x85 or 0xC or 0x30 or 0xA or 5 or 0x18 or 0x47 or 0x7D or 0xB => true,
        // WM_VSCROLL, WM_MOUSEWHEEL, WM_LBUTTON*, WM_NCLBUTTON*, WM_NCMOUSELEAVE,
        // WM_KEYDOWN, WM_CHAR, WM_CAPTURECHANGED.
        0x115 or 0x20A or 0x201 or 0x202 or 0x203 or 0xA1 or 0xA2 or 0xA3 or 0x2A2 or
        0x100 or 0x102 or 0x215 => true,
        0xA0 => wp == 7, // WM_NCMOUSEMOVE over HTVSCROLL
        0x200 or 0x113 => GetCapture() == hwnd, // Selection autoscroll during mouse capture
        // EDIT selection, scrolling, formatting and editing messages.
        0xB1 or 0xB3 or 0xB4 or 0xB5 or 0xB6 or 0xB7 or 0xC2 or 0xC7 or 0xC8 or 0xD0 or
        0xD3 or 0x300 or 0x302 or 0x303 or 0x304 => true,
        // LISTBOX content, selection, top index and row-height messages.
        >= 0x180 and <= 0x186 or 0x18D or 0x196 or 0x197 or 0x19B or 0x19E or 0x1A0 or 0x1A7 => true,
        _ => false
    };

    private static void PaintScrollbar(nint hwnd, nint printDc)
    {
        if ((GetWindowLongW(hwnd, -16) & VerticalScrollbar) == 0 || !IsWindowVisible(hwnd) || SystemDrawing())
            return;

        var info = new ScrollbarInfo { Size = (uint)sizeof(ScrollbarInfo) };
        if (!GetScrollBarInfo(hwnd, -5, ref info) || (info.State[0] & ScrollHidden) != 0 || // OBJID_VSCROLL
            !GetWindowRect(hwnd, out Rect window) || !GetClientRect(hwnd, out Rect client))
            return;

        MapWindowPoints(hwnd, 0, ref client, 2);
        // The system supplies screen coordinates. Restrict the drawing further to the client
        // height and the space to either side of the client, so the frame and text stay visible.
        Rect bar = info.Bounds;
        Rect clip = new()
        {
            Left = Math.Max(bar.Left, window.Left) - window.Left,
            Top = Math.Max(bar.Top, client.Top) - window.Top,
            Right = Math.Min(bar.Right, window.Right) - window.Left,
            Bottom = Math.Min(bar.Bottom, client.Bottom) - window.Top
        };
        if (bar.Right > client.Right)
            clip.Left = Math.Max(clip.Left, client.Right - window.Left);
        else if (bar.Left < client.Left)
            clip.Right = Math.Min(clip.Right, client.Left - window.Left);
        else
            return;

        int width = bar.Right - bar.Left, height = bar.Bottom - bar.Top;
        if (width < 2 || height < 2 || clip.Right <= clip.Left || clip.Bottom <= clip.Top)
            return;

        nint dc = printDc != 0 ? printDc : GetWindowDC(hwnd);
        if (dc == 0) return;
        int saved = SaveDC(dc);
        if (saved != 0)
        {
            if (IntersectClipRect(dc, clip.Left, clip.Top, clip.Right, clip.Bottom) > 1)
            {
                int x = bar.Left - window.Left, y = bar.Top - window.Top;
                int dpi = (int)GetDpiForWindow(hwnd);
                nint brush = GetStockObject(18); // DC_BRUSH
                SetDCBrushColor(dc, Disabled);
                FillRect(dc, in clip, brush);
                bool enabled = IsWindowEnabled(hwnd) && (info.State[0] & ScrollUnavailable) == 0;
                int button = Math.Clamp(info.LineButton, 0, height / 2);

                // The state indices are the scrollbar, top button, upper track, thumb,
                // lower track and bottom button. Use the actual native geometry.
                if (enabled && (info.State[3] & (ScrollUnavailable | ScrollHidden)) == 0)
                {
                    int top = Math.Clamp(info.ThumbTop, button, height - button);
                    int bottom = Math.Clamp(info.ThumbBottom, top, height - button);
                    int thumbWidth = Math.Min(width, Dip(6, dpi));
                    if (thumbWidth > 1 && bottom - top > 1)
                    {
                        int left = x + (width - thumbWidth) / 2;
                        var thumb = new Rect { Left = left, Top = y + top, Right = left + thumbWidth, Bottom = y + bottom };
                        uint color = (info.State[3] & ScrollPressed) != 0 ? Muted : StrongLine;
                        Box(dc, thumb, Math.Min(thumbWidth, bottom - top) / 2, color, color);
                    }
                }

                if (button > 0)
                {
                    ScrollbarArrow(dc, x + width / 2, y + button / 2, width, button, dpi, -1, enabled, info.State[1]);
                    ScrollbarArrow(dc, x + width / 2, y + height - button + button / 2, width, button, dpi, 1, enabled, info.State[5]);
                }
            }
            RestoreDC(dc, saved);
        }
        if (printDc == 0) ReleaseDC(hwnd, dc);
    }

    private static void ScrollbarArrow(nint dc, int x, int y, int width, int height, int dpi, int direction, bool enabled, uint state)
    {
        if ((state & ScrollHidden) != 0) return;
        int half = Math.Min(Dip(3, dpi), Math.Min(width, height) / 3);
        if (half < 1) return;
        uint color = !enabled || (state & ScrollUnavailable) != 0 ? Line : (state & ScrollPressed) != 0 ? Ink : Muted;
        nint pen = CreatePen(0, Math.Max(1, Dip(1, dpi)), color);
        if (pen == 0) return;
        nint old = SelectObject(dc, pen);
        MoveToEx(dc, x - half, y - direction, 0);
        LineTo(dc, x, y + direction * half);
        LineTo(dc, x + half, y - direction);
        SelectObject(dc, old);
        DeleteObject(pen);
    }

    [DllImport("user32", ExactSpelling = true)] private static extern bool GetScrollBarInfo(nint hwnd, int objectId, ref ScrollbarInfo info);
    [DllImport("user32", ExactSpelling = true)] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("gdi32", ExactSpelling = true)] private static extern int IntersectClipRect(nint dc, int left, int top, int right, int bottom);
}
