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

    // Classic white and blue from the shared design palette, expressed as COLORREF.
    private const uint SidebarColor = 0xFCF9F7, CurrentColor = 0xFCE6DC, AccentColor = 0xEB6325;
    private const uint TextColor = 0x37291F;
    private const uint RefreshDpiMessage = 0x8001;
    private nint sidebarBrush;
    private nint bodyFont, headingFont, versionFont;
    private uint fontDpi;

    private static bool SystemContrast()
    {
        var contrast = new ContrastOptions { Size = (uint)sizeof(ContrastOptions) };
        return !SystemParametersInfoW(0x42, contrast.Size, ref contrast, 0) || (contrast.Flags & 1) != 0;
    }

    private nint SidebarBrush => SystemContrast() ? GetSysColorBrush(5) : sidebarBrush;

    private void DrawSettingsBackground(nint hwnd, nint dc)
    {
        GetClientRect(hwnd, out var client);
        FillRect(dc, in client, GetSysColorBrush(5));
        var panel = new DialogRect { Right = 110, Bottom = 213 };
        MapDialogRect(hwnd, ref panel);
        nint brush = SidebarBrush;
        if (brush != 0)
            FillRect(dc, in panel, brush);
        var actions = new DialogRect { Top = panel.Bottom, Right = client.Right, Bottom = client.Bottom };
        if (brush != 0)
            FillRect(dc, in actions, brush);
    }

    private void ApplySettingsFonts(nint hwnd)
    {
        uint dpi = GetDpiForWindow(hwnd);
        nint oldHeading = 0, oldVersion = 0;
        if (fontDpi != dpi)
        {
            oldHeading = headingFont;
            oldVersion = versionFont;
            // Keep the dialog template font for MapDialogRect and DPI scaling.
            nint oldBody = bodyFont;
            bodyFont = NativeControls.CreateUiFont((int)((13 * dpi + 48) / 96));
            nint dialogFont = SendMessageW(hwnd, 0x31, 0, 0);
            NativeControls.SetChildFont(hwnd, bodyFont != 0 ? bodyFont : dialogFont);
            // The read-only path is sized for the narrower dialog font.
            SendMessageW(GetDlgItem(hwnd, DataDirectoryId), 0x30, (nuint)dialogFont, 0);
            if (oldBody != 0) DeleteObject(oldBody);
            headingFont = NativeControls.CreateUiFont((int)((14 * dpi + 48) / 96), 600);
            versionFont = CreateFontW(-(int)((22 * dpi + 48) / 96), 0, 0, 0, 600,
                0, 0, 0, 1, 0, 0, 4, 0, "Segoe UI");
            fontDpi = dpi;
        }
        foreach (int id in new[] { GeneralHeadingId, PageTitleId, DataDirectoryLabelId, AboutVersionId,
            RuleExclusionLabelId, RuleListLabelId, 107, 200 })
        {
            nint item = GetDlgItem(hwnd, id);
            nint font = id == AboutVersionId ? versionFont : headingFont;
            if (item != 0)
                SendMessageW(item, 0x30, (nuint)(font != 0 ? font : SendMessageW(hwnd, 0x31, 0, 0)), 1);
        }
        if (oldHeading != 0) DeleteObject(oldHeading);
        if (oldVersion != 0) DeleteObject(oldVersion);
    }

    private void ReleaseSettingsAppearance()
    {
        if (bodyFont != 0) DeleteObject(bodyFont);
        if (headingFont != 0) DeleteObject(headingFont);
        if (versionFont != 0) DeleteObject(versionFont);
        if (sidebarBrush != 0) DeleteObject(sidebarBrush);
    }

    private static void DrawNavigation(NavigationItem item, bool detailPage)
    {
        if (item.Index > AboutPage) return;
        int dpi = (int)GetDpiForWindow(item.Window);
        int Dip(int value) => (value * dpi + 48) / 96;
        bool system = SystemContrast();
        bool selected = (item.State & 1) != 0 || detailPage && item.Index == GeneralPage;
        var row = item.Bounds;
        nint dc = item.Dc;
        nint background = system ? 0 : CreateSolidBrush(SidebarColor);
        FillRect(dc, in row, background != 0 ? background : GetSysColorBrush(5));
        if (background != 0) DeleteObject(background);
        row.Left += Dip(2);
        row.Right -= Dip(2);
        row.Top += Dip(2);
        row.Bottom -= Dip(2);
        if (selected)
        {
            if (system)
                FillRect(dc, in row, GetSysColorBrush(13));
            else
            {
                nint fill = CreateSolidBrush(CurrentColor);
                nint oldBrush = SelectObject(dc, fill);
                nint oldPen = SelectObject(dc, GetStockObject(8)); // NULL_PEN
                RoundRect(dc, row.Left, row.Top, row.Right, row.Bottom, Dip(12), Dip(12));
                SelectObject(dc, oldPen);
                SelectObject(dc, oldBrush);
                DeleteObject(fill);
            }
        }
        uint color = system ? GetSysColor(selected ? 14 : 8) : TextColor;
        uint oldColor = SetTextColor(dc, color);
        int oldMode = SetBkMode(dc, 1);
        var label = row;
        label.Left += Dip(15);
        const uint textFlags = 0x04 | 0x20 | 0x800;
        nint font = CreateFontW(-Dip(15), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe MDL2 Assets");
        if (font != 0)
        {
            nint oldFont = SelectObject(dc, font);
            if (oldFont != 0)
            {
                string glyph = item.Index switch { 0 => "\uE713", 1 => "\uE7F4", 2 => "\uE721", _ => "\uE946" };
                if (selected && !system) SetTextColor(dc, AccentColor);
                DrawTextW(dc, glyph, -1, ref label, textFlags);
                SetTextColor(dc, color);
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

    [DllImport("user32")] private static extern bool GetClientRect(nint window, out DialogRect rect);
    [DllImport("user32")] private static extern bool InvalidateRect(nint window, nint rect, bool erase);
    [DllImport("user32", ExactSpelling = true)] private static extern bool PostMessageW(nint window, uint message, nuint wp, nint lp);
    [DllImport("gdi32")] private static extern nint GetStockObject(int index);
    [DllImport("gdi32")] private static extern bool RoundRect(nint dc, int left, int top, int right, int bottom, int width, int height);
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
