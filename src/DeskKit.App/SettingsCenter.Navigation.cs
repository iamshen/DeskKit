using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class SettingsCenter
{
    [StructLayout(LayoutKind.Sequential)]
    private struct NavigationItem
    {
        public uint Type, Id, Index, Action, State;
        public nint Window, Dc;
        public DialogRect Bounds;
        public nuint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ContrastOptions
    {
        public uint Size, Flags;
        public nint Scheme;
    }

    private static void DrawNavigation(NavigationItem item)
    {
        if (item.Index > AboutPage) return;
        int dpi = (int)GetDpiForWindow(item.Window);
        int Dip(int value) => (value * dpi + 48) / 96;
        var contrast = new ContrastOptions { Size = (uint)sizeof(ContrastOptions) };
        bool system = !SystemParametersInfoW(0x42, contrast.Size, ref contrast, 0) || (contrast.Flags & 1) != 0;
        bool selected = (item.State & 1) != 0;
        var row = item.Bounds;
        nint dc = item.Dc;
        FillRect(dc, in row, GetSysColorBrush(5));
        row.Top += Dip(2);
        row.Bottom -= Dip(2);
        if (selected)
        {
            nint fill = system ? 0 : CreateSolidBrush(0xEFEBE8);
            FillRect(dc, in row, fill != 0 ? fill : GetSysColorBrush(13));
            if (fill != 0) DeleteObject(fill);
            else system = true;
        }
        uint color = system ? GetSysColor(selected ? 14 : 8) : selected ? 0xB64F1Cu : 0x5A4236u;
        uint oldColor = SetTextColor(dc, color);
        int oldMode = SetBkMode(dc, 1);
        var label = row;
        label.Left += Dip(12);
        const uint textFlags = 0x04 | 0x20 | 0x800; // vertically centered, single line, literal text
        nint font = CreateFontW(-Dip(14), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe MDL2 Assets");
        if (font != 0)
        {
            nint oldFont = SelectObject(dc, font);
            if (oldFont != 0)
            {
                string glyph = item.Index switch { 0 => "\uE713", 1 => "\uE7F4", 2 => "\uE721", _ => "\uE946" };
                DrawTextW(dc, glyph, -1, ref label, textFlags);
                SelectObject(dc, oldFont);
                label.Left += Dip(24);
            }
            DeleteObject(font);
        }
        DrawTextW(dc, PageNames[item.Index], -1, ref label, textFlags);
        SetBkMode(dc, oldMode);
        SetTextColor(dc, oldColor);
        if ((item.State & 0x110) == 0x10) DrawFocusRect(dc, in row);
    }

    [DllImport("user32")] private static extern bool SystemParametersInfoW(uint action, uint size, ref ContrastOptions value, uint flags);
    [DllImport("user32")] private static extern int FillRect(nint dc, in DialogRect rect, nint brush);
    [DllImport("user32")] private static extern bool DrawFocusRect(nint dc, in DialogRect rect);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int DrawTextW(nint dc, string text, int length, ref DialogRect rect, uint flags);
    [DllImport("gdi32")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern int SetBkMode(nint dc, int mode);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint value);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint value);
    [DllImport("gdi32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateFontW(int height, int width, int escape, int orientation, int weight, uint italic,
        uint underline, uint strike, uint charset, uint output, uint clip, uint quality, uint family, string name);
}
