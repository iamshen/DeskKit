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
        SetWindowLongPtrW(window, -16, GetWindowLongPtrW(window, -16) & ~0x00C40000);
        if (!SetWindowPos(window, 0, 0, 0, DesktopDip(340), DesktopDip(410), 0x36)) throw new Win32Exception();
        RefreshDesktopPalette();
        Layout();
    }

    private void LayoutDesktop()
    {
        int D(int value) => DesktopDip(value);
        GetClientRect(window, out Rect bounds);
        int left = D(12), gap = D(8), width = Math.Max(1, bounds.Right - 2 * left);
        int buttonHeight = D(24), labelHeight = D(18), labelGap = D(2), groupGap = D(10);
        int newListWidth = Math.Min(width, D(100)), editWidth = D(68), moveWidth = D(100);
        int right = left + width;
        void Place(int id, int x, int y, int w, int h) => MoveWindow(GetDlgItem(window, id), x, y, Math.Max(1, w), Math.Max(1, h), true);

        Place(DesktopTitleId, left, D(6), width - D(64), D(20));
        Place(DesktopMenuId, right - D(50), D(2), D(28), D(28));
        Place(DesktopCloseId, right - D(20), D(2), D(28), D(28));

        int y = D(32) + groupGap;
        Place(FilterLabelId, left, y, width, labelHeight);
        y += labelHeight + labelGap;
        bool newListWrapped = width < D(80) + gap + newListWidth;
        int fieldWidth = newListWrapped ? width : width - newListWidth - gap;
        SendMessageW(filter, 0x153, unchecked((nuint)(nint)(-1)), D(18)); // CB_SETITEMHEIGHT: selection field
        SendMessageW(filter, 0x153, 0, buttonHeight); // dropdown rows
        Place(FilterId, left, y, fieldWidth, D(180));
        GetWindowRect(filter, out Rect filterBounds);
        int filterHeight = Math.Max(1, filterBounds.Bottom - filterBounds.Top);
        if (newListWrapped)
        {
            y += filterHeight + gap;
            Place(NewListId, right - newListWidth, y, newListWidth, buttonHeight);
            y += buttonHeight;
        }
        else
        {
            // The combo box has a system-managed closed height independent of MoveWindow's drop-down height.
            Place(NewListId, right - newListWidth, y, newListWidth, filterHeight);
            y += filterHeight;
        }

        y += groupGap;
        Place(InputLabelId, left, y, width, labelHeight);
        y += labelHeight + labelGap;
        Place(InputId, left, y, width, buttonHeight);
        y += buttonHeight + groupGap;

        bool actionsWrapped = width < D(80) + editWidth + moveWidth + 2 * gap;
        Place(ListLabelId, left, y + (actionsWrapped ? 0 : (buttonHeight - labelHeight) / 2),
            actionsWrapped ? width : width - editWidth - moveWidth - 2 * gap, labelHeight);
        if (actionsWrapped) y += labelHeight + labelGap;
        if (width < editWidth + moveWidth + gap)
        {
            // Shrink the shorter action first on exceptionally narrow work areas.
            moveWidth = Math.Min(moveWidth, Math.Max(1, (width - gap) * 3 / 5));
            editWidth = Math.Max(1, width - gap - moveWidth);
        }
        Place(EditId, right - moveWidth - gap - editWidth, y, editWidth, buttonHeight);
        Place(MoveId, right - moveWidth, y, moveWidth, buttonHeight);
        y += buttonHeight + labelGap;

        int bottom = Math.Max(y, bounds.Bottom - D(12));
        int foldTop = Math.Max(y, bottom - buttonHeight);
        Place(ListId, left, y, width, (showCompletedGroup ? foldTop - gap : bottom) - y);
        Place(FoldCompletedId, left, foldTop, width, buttonHeight);
        SendMessageW(list, LbSetItemHeight, 0, D(32));
    }

    private static uint ColorRef(uint rgb) => (rgb >> 16) | (rgb & 0xFF00) | ((rgb & 0xFF) << 16);

    private void RefreshDesktopPalette()
    {
        desktopColors = NoteColors.UsesDarkTheme ? new(0x181A1F, 0x181A1F, 0xF3F4F6) : new(0xF7F9FC, 0xF7F9FC, 0x1F2937);
        if (desktopBrush != 0) DeleteObject(desktopBrush);
        desktopBrush = CreateSolidBrush(ColorRef(desktopColors.Body));
        InvalidateRect(window, 0, true);
        foreach (int id in new[] { FilterLabelId, FilterId, NewListId, InputLabelId, InputId, ListLabelId,
                     ListId, EditId, MoveId, FoldCompletedId, DesktopTitleId, DesktopMenuId, DesktopCloseId })
            InvalidateRect(GetDlgItem(window, id), 0, true);
        PaintInputFrame(input, 0);
    }

    private string ControlText(nint control)
    {
        int length = GetWindowTextLengthW(control);
        if (length == 0) return "";
        var text = new char[length + 1];
        fixed (char* buffer = text)
            length = GetWindowTextW(control, buffer, text.Length);
        return new string(text, 0, length);
    }

    private string FilterText(int index) => (uint)index < (uint)StandardFilters.Length ? StandardFilters[index] :
        index >= StandardFilters.Length && index - StandardFilters.Length < names.Length ? ListTitle(names[index - StandardFilters.Length]) : "";

    private bool DrawDesktopControl(int id, in DrawItem item)
    {
        if (desktopBrush == 0) return false;
        bool label = id is DesktopTitleId or FilterLabelId or InputLabelId or ListLabelId;
        bool choice = id == FilterId;
        if (!label && !choice && id is not (NewListId or EditId or MoveId or FoldCompletedId)) return false;
        var bounds = item.Bounds;
        string text = choice ? FilterText((int)item.Index) : ControlText(item.Control);
        DrawDesktopText(item.Dc, bounds, text, !label && !choice, false, (item.State & (1u | 0x40)) != 0,
            !label && (item.State & 0x10) != 0, !label && (item.State & 4) != 0, id == DesktopTitleId);
        return true;
    }

    private void DrawDesktopText(nint dc, Rect bounds, string text, bool button, bool combo, bool highlighted, bool focused, bool disabled, bool title = false)
    {
        try
        {
            drawingIdle.Mark(window);
            (renderer ??= new()).DrawControl(dc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, GetDpiForWindow(window),
                text, button, combo, highlighted, focused, disabled, title);
        }
        catch (Exception error) when (error is COMException or Win32Exception)
        {
            FillRect(dc, in bounds, desktopBrush);
            SetTextColor(dc, ColorRef(desktopColors.Text));
            SetBkColor(dc, ColorRef(desktopColors.Body));
            DrawTextW(dc, text, text.Length, ref bounds, button ? 0x8825u : 0x8824u);
            if (focused) DrawFocusRect(dc, in bounds);
        }
    }

    private bool HandleDesktopControl(nint control, uint message, nuint key, nint parameter, out nint result)
    {
        result = 0;
        if (desktopBrush == 0) return false;
        if (control == input)
        {
            if (message == 0x85) // WM_NCPAINT: keep the native edit, replace its system-drawn frame.
            {
                PaintInputFrame(control, 0);
                return true;
            }
            if (message is 0x7 or 0x8) // WM_SETFOCUS / WM_KILLFOCUS
            {
                result = DefSubclassProc(control, message, key, parameter);
                PaintInputFrame(control, 0);
                return true;
            }
            if (message == 0x317 && (parameter & 2) != 0) // WM_PRINT | PRF_NONCLIENT
            {
                result = DefSubclassProc(control, message, key, parameter);
                PaintInputFrame(control, (nint)key);
                return true;
            }
        }
        if (control != filter) return false;
        if (message is 0x0F or 0x318) // WM_PAINT / WM_PRINTCLIENT
        {
            result = DefSubclassProc(control, message, key, parameter);
            nint dc = message == 0x0F ? GetDC(control) : (nint)key;
            if (dc != 0)
            {
                try
                {
                    GetClientRect(control, out Rect bounds);
                    DrawDesktopText(dc, bounds, FilterText((int)SendMessageW(control, CbGetCurSel, 0, 0)), false, true,
                        SendMessageW(control, 0x157, 0, 0) != 0, GetFocus() == control, false); // CB_GETDROPPEDSTATE
                }
                finally { if (message == 0x0F) ReleaseDC(control, dc); }
            }
            return true;
        }
        if (message is 0x7 or 0x8 or CbSetCurSel or 0x14F) // focus, selection, CB_SHOWDROPDOWN
        {
            result = DefSubclassProc(control, message, key, parameter);
            InvalidateRect(control, 0, false);
            return true;
        }
        return false;
    }

    private void PaintInputFrame(nint control, nint printDc)
    {
        if (!GetWindowRect(control, out Rect windowBounds) || !GetClientRect(control, out Rect client)) return;
        Point origin = default;
        if (!ClientToScreen(control, ref origin)) return;
        int width = windowBounds.Right - windowBounds.Left, height = windowBounds.Bottom - windowBounds.Top;
        int clientLeft = origin.X - windowBounds.Left, clientTop = origin.Y - windowBounds.Top;
        int clientRight = clientLeft + client.Right, clientBottom = clientTop + client.Bottom;
        bool focused = GetFocus() == control;
        // Match the Direct2D combo outline against the same opaque body color.
        uint border = focused ? desktopColors.Text : BlendColor(desktopColors.Body, desktopColors.Text, .45);
        nint brush = CreateSolidBrush(ColorRef(border));
        nint dc = printDc != 0 ? printDc : GetWindowDC(control);
        try
        {
            if (dc == 0 || brush == 0) return;
            Fill(0, 0, width, clientTop);
            Fill(0, clientBottom, width, height);
            Fill(0, clientTop, clientLeft, clientBottom);
            Fill(clientRight, clientTop, width, clientBottom);
            void Fill(int left, int top, int right, int bottom)
            {
                var bounds = new Rect { Left = left, Top = top, Right = right, Bottom = bottom };
                FillRect(dc, in bounds, desktopBrush);
            }
            var outline = new Rect { Right = width, Bottom = height };
            FrameRect(dc, in outline, brush);
        }
        finally
        {
            if (printDc == 0 && dc != 0) ReleaseDC(control, dc);
            if (brush != 0) DeleteObject(brush);
        }
    }

    private static uint BlendColor(uint from, uint to, double amount)
    {
        uint Channel(int shift) => (uint)Math.Round((from >> shift & 255) * (1 - amount) + (to >> shift & 255) * amount);
        return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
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
    [DllImport("user32")] private static extern nint GetDC(nint window);
    [DllImport("user32")] private static extern nint GetWindowDC(nint window);
    [DllImport("user32")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32")] private static extern nint GetFocus();
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32")] private static extern int FrameRect(nint dc, in Rect bounds, nint brush);
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("gdi32")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern uint SetBkColor(nint dc, uint color);
}
