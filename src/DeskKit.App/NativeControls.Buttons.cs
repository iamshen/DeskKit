using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe partial class NativeControls
{
    private static void PaintButton(nint hwnd, nint dc, Rect rect, int dpi, bool hot, bool primary, bool check)
    {
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return;

        bool enabled = IsWindowEnabled(hwnd);
        bool pressed = enabled && (SendMessageW(hwnd, 0x00F2, 0, 0) & 4) != 0; // BM_GETSTATE / BST_PUSHED
        bool focused = enabled && GetFocus() == hwnd && (SendMessageW(hwnd, 0x0129, 0, 0) & 1) == 0; // WM_QUERYUISTATE / UISF_HIDEFOCUS
        hot &= enabled;

        if (check)
        {
            int size = Math.Min(Dip(16, dpi), Math.Min(width, height));
            int top = rect.Top + (height - size) / 2;
            Rect indicator = new() { Left = rect.Left, Top = top, Right = rect.Left + size, Bottom = top + size };
            nint state = SendMessageW(hwnd, 0x00F0, 0, 0); // BM_GETCHECK
            bool selected = state != 0;
            uint fill = !enabled ? Disabled : selected
                ? pressed ? AccentPressed : hot ? AccentHover : Accent
                : pressed ? Pressed : hot ? Hover : White;
            uint stroke = !enabled ? Line : selected ? fill : pressed ? AccentPressed : hot ? Accent : StrongLine;
            Box(dc, indicator, Dip(4, dpi), fill, stroke);
            if (selected)
                PaintCheckMark(dc, indicator, dpi, enabled ? White : Muted);

            rect.Left = indicator.Right + Dip(7, dpi);
            if (rect.Left < rect.Right)
            {
                Label(hwnd, dc, rect, enabled ? Ink : Muted, center: false);
                rect.Left = Math.Max(indicator.Right + 1, rect.Left - Dip(2, dpi));
            }
            else rect = indicator;

            if (focused && rect.Bottom - rect.Top > 2)
            {
                rect.Top++;
                rect.Bottom--;
                Focus(dc, rect);
            }
            return;
        }

        uint background = !enabled ? Disabled : primary
            ? pressed ? AccentPressed : hot ? AccentHover : Accent
            : pressed ? Pressed : hot ? Hover : White;
        uint border = enabled && primary ? background : enabled && (hot || pressed) ? StrongLine : Line;
        Box(dc, rect, Dip(6, dpi), background, border);
        uint text = !enabled ? Muted : primary ? White : Ink;
        int margin = Math.Min(Dip(3, dpi), width / 4);
        rect.Left += margin;
        rect.Right -= margin;
        Label(hwnd, dc, rect, text, center: true);

        if (focused)
        {
            int inset = Dip(3, dpi);
            rect.Top += inset;
            rect.Bottom -= inset;
            if (rect.Right > rect.Left && rect.Bottom > rect.Top)
                Focus(dc, rect);
        }
    }

    private static void PaintCheckMark(nint dc, Rect rect, int dpi, uint color)
    {
        nint font = CheckMarkFont(-Dip(11, dpi), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 4, 0, "Segoe MDL2 Assets");
        if (font == 0) return;
        nint oldFont = SelectObject(dc, font);
        if (oldFont == 0 || oldFont == -1)
        {
            DeleteObject(font);
            return;
        }

        int oldMode = SetBkMode(dc, 1); // TRANSPARENT
        uint oldColor = SetTextColor(dc, color);
        char glyph = '\uE73E';
        DrawTextW(dc, &glyph, 1, ref rect, 0x825); // DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX
        SetTextColor(dc, oldColor);
        SetBkMode(dc, oldMode);
        SelectObject(dc, oldFont);
        DeleteObject(font);
    }

    [DllImport("gdi32", EntryPoint = "CreateFontW", CharSet = CharSet.Unicode)]
    private static extern nint CheckMarkFont(int height, int width, int escapement, int orientation, int weight,
        uint italic, uint underline, uint strikeout, uint charset, uint outputPrecision, uint clipPrecision,
        uint quality, uint pitchAndFamily, string face);
}
