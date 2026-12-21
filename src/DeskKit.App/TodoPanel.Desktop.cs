using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class TodoPanel
{
    private const int DesktopTitleId = 111, DesktopMenuId = 112, DesktopCloseId = 113;
    private nint desktopBrush;
    private NoteHeader? desktopHeader;
    private NoteColors desktopColors;

    private int DesktopDip(int value) => (int)Math.Round(value * GetDpiForWindow(window) / 96d);

    private void InitializeDesktop()
    {
        foreach (int id in new[] { DesktopMenuId, DesktopCloseId })
            if (!SetWindowSubclass(GetDlgItem(window, id), &ControlProc, 1, GCHandle.ToIntPtr(self))) throw new Win32Exception();
        foreach (int id in new[] { NewListId, EditId, MoveId, FoldCompletedId })
        {
            nint control = GetDlgItem(window, id);
            SetWindowLongPtrW(control, -16, GetWindowLongPtrW(control, -16) | 0x8000); // BS_FLAT
        }
        SetWindowLongPtrW(window, -16, GetWindowLongPtrW(window, -16) & ~0x00C40000);
        if (!SetWindowPos(window, 0, 0, 0, DesktopDip(340), DesktopDip(410), 0x36)) throw new Win32Exception();
        RefreshDesktopPalette();
        Layout();
    }

    private static uint ColorRef(uint rgb) => (rgb >> 16) | (rgb & 0xFF00) | ((rgb & 0xFF) << 16);

    private void RefreshDesktopPalette()
    {
        desktopColors = NoteColors.UsesDarkTheme ? new(0x181A1F, 0x181A1F, 0xF3F4F6) : new(0xF7F9FC, 0xF7F9FC, 0x1F2937);
        if (desktopBrush != 0) DeleteObject(desktopBrush);
        desktopBrush = CreateSolidBrush(ColorRef(desktopColors.Body));
        InvalidateRect(window, 0, true);
    }

    private nint ColorDesktopControl(nint dc)
    {
        if (desktopBrush == 0) return 0;
        SetTextColor(dc, ColorRef(desktopColors.Text));
        SetBkColor(dc, ColorRef(desktopColors.Body));
        return desktopBrush;
    }

    private nint DesktopHit(nint parameter)
    {
        if (!GetWindowRect(window, out Rect bounds)) return 1;
        int x = unchecked((short)parameter) - bounds.Left, y = unchecked((short)(parameter >> 16)) - bounds.Top;
        int edge = DesktopDip(5);
        if (y >= bounds.Bottom - bounds.Top - edge) return x < edge ? 16 : x >= bounds.Right - bounds.Left - edge ? 17 : 15;
        if (y < DesktopDip(32)) return 2;
        if (x < edge) return 10;
        if (x >= bounds.Right - bounds.Left - edge) return 11;
        return 1;
    }

    private void DrawDesktopAction(int id, in DrawItem item)
    {
        if (desktopBrush == 0) return;
        drawingIdle.Mark(window);
        (desktopHeader ??= new()).DrawAction(item.Dc, item.Bounds.Right, item.Bounds.Bottom, GetDpiForWindow(window),
            desktopColors, id == DesktopMenuId ? 2 : 3, (item.State & 1) != 0, (item.State & 0x10) != 0);
    }

    [DllImport("user32")] private static extern bool GetWindowRect(nint window, out Rect bounds);
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("gdi32")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern uint SetBkColor(nint dc, uint color);
}
