using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class TodoPanel
{
    private const int DesktopTitleId = 111, DesktopMenuId = 112, DesktopCloseId = 113, AddId = 114;
    private const uint CreateListCommand = 0x1210, EditCommand = 0x1220, MoveCommand = 0x1230;
    private nint desktopBrush;
    private int headerLine, inputLine;
    private NoteHeader? desktopHeader;
    private NoteColors desktopColors;

    private int DesktopDip(int value) => (int)Math.Round(value * GetDpiForWindow(window) / 96d);

    internal static void AppendListActions(WidgetMenu menu)
    {
        menu.Command(CreateListCommand);
        menu.Command(EditCommand);
        menu.Command(MoveCommand);
        menu.Divider();
    }

    private void InitializeDesktop()
    {
        foreach (int id in new[] { DesktopMenuId, DesktopCloseId, AddId })
        {
            nint button = GetDlgItem(window, id);
            if (!SetWindowSubclass(button, &ControlProc, 1, GCHandle.ToIntPtr(self))) throw new Win32Exception();
            ActionHint.Attach(button);
        }
        SetWindowLongPtrW(window, -16, GetWindowLongPtrW(window, -16) & ~0x00C40000);
        if (!SetWindowPos(window, 0, 0, 0, DesktopDip(340), DesktopDip(410), 0x36)) throw new Win32Exception();
        nint menu = GetSystemMenu(window, false);
        if (!InsertMenuW(menu, 0, 0x400, CreateListCommand, "新建清单…") ||
            !InsertMenuW(menu, 1, 0x400, EditCommand, "编辑待办…\tF2") ||
            !InsertMenuW(menu, 2, 0x400, MoveCommand, "移到清单…") ||
            !InsertMenuW(menu, 3, 0xC00, 0, ""))
            throw new Win32Exception();
        SetWindowLongPtrW(window, -20, GetWindowLongPtrW(window, -20) | 0x80000);
        if (!SetLayeredWindowAttributes(window, 0, 179, 2)) throw new Win32Exception();
        RefreshDesktopPalette();
        UpdateRowCommands();
        Layout();
    }

    private void LayoutDesktop()
    {
        int D(int value) => DesktopDip(value);
        GetClientRect(window, out Rect bounds);
        int left = D(12), gap = D(8), width = Math.Max(1, bounds.Right - 2 * left);
        int right = left + width;
        void Place(int id, int x, int y, int w, int h) =>
            MoveWindow(GetDlgItem(window, id), x, y, Math.Max(0, w), Math.Max(0, h), true);

        // Keep native label associations for MSAA without reserving visible rows.
        Place(FilterLabelId, left, 0, 0, 0);
        Place(InputLabelId, left, 0, 0, 0);
        Place(ListLabelId, left, 0, 0, 0);
        Place(DesktopTitleId, left, D(8), D(52), D(28));
        Place(DesktopMenuId, right - D(56), D(8), D(28), D(28));
        Place(DesktopCloseId, right - D(28), D(8), D(28), D(28));
        bool wrap = width < D(204);
        int fieldWidth = wrap ? width : Math.Min(D(120), width - D(124));
        int filterTop = D(wrap ? 38 : 10);
        SendMessageW(filter, 0x153, unchecked((nuint)(nint)(-1)), D(18));
        SendMessageW(filter, 0x153, 0, D(28));
        Place(FilterId, wrap ? left : right - D(64) - fieldWidth, filterTop, fieldWidth, D(180));
        GetWindowRect(filter, out Rect closed);
        int top = Math.Max(D(36), filterTop + closed.Bottom - closed.Top) + gap;
        int bottom = Math.Max(top + D(32), bounds.Bottom - D(12) - D(32));
        Place(InputId, left, bottom + D(6), width - D(32) - gap, D(20));
        Place(AddId, right - D(32), bottom, D(32), D(32));
        headerLine = top - D(4);
        inputLine = bottom - D(4);
        int foldTop = bottom - gap - D(24);
        Place(FoldCompletedId, left, foldTop, width, D(24));
        Place(ListId, left, top, width, (showCompletedGroup ? foldTop : bottom) - gap - top);
        SendMessageW(list, LbSetItemHeight, 0, D(32));
        InvalidateRect(window, 0, true);
    }

    private void PaintDesktopBackground(nint dc)
    {
        GetClientRect(window, out Rect bounds);
        FillRect(dc, in bounds, desktopBrush);
        int inset = DesktopDip(12);
        nint brush = CreateSolidBrush(ColorRef(0x33353A /* white at 12% on the dark body */));
        if (brush == 0) return;
        try
        {
            var line = new Rect { Left = inset, Right = bounds.Right - inset, Top = headerLine, Bottom = headerLine + 1 };
            FillRect(dc, in line, brush);
            line.Top = inputLine;
            line.Bottom = inputLine + 1;
            FillRect(dc, in line, brush);
        }
        finally { DeleteObject(brush); }
    }

    [DllImport("user32")] private static extern nint GetSystemMenu(nint hwnd, bool revert);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool InsertMenuW(nint menu, uint position, uint flags, nuint id, string text);
    [DllImport("user32")] private static extern int EnableMenuItem(nint menu, uint id, uint flags);
    [DllImport("user32", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);

    private static uint ColorRef(uint rgb) => (rgb >> 16) | (rgb & 0xFF00) | ((rgb & 0xFF) << 16);

    private void RefreshDesktopPalette()
    {
        desktopColors = new(0x181A1F, 0x181A1F, 0xFFFFFF);
        if (desktopBrush != 0) DeleteObject(desktopBrush);
        desktopBrush = CreateSolidBrush(ColorRef(desktopColors.Body));
        InvalidateRect(window, 0, true);
        foreach (int id in new[] { FilterLabelId, FilterId, AddId, InputLabelId, InputId, ListLabelId,
                     ListId, FoldCompletedId, DesktopTitleId, DesktopMenuId, DesktopCloseId })
            InvalidateRect(GetDlgItem(window, id), 0, true);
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
        if (!label && !choice && id is not (AddId or FoldCompletedId)) return false;
        var bounds = item.Bounds;
        string text = choice ? FilterText((int)item.Index) : ControlText(item.Control);
        DrawDesktopText(item.Dc, bounds, text, !label && !choice, false, (item.State & (1u | 0x40)) != 0,
            !label && (item.State & 0x10) != 0, !label && (item.State & 4) != 0, id == DesktopTitleId, id == AddId);
        return true;
    }

    private void DrawDesktopText(nint dc, Rect bounds, string text, bool button, bool combo, bool highlighted, bool focused, bool disabled, bool title = false, bool add = false)
    {
        try
        {
            drawingIdle.Mark(window);
            (renderer ??= new()).DrawControl(dc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, GetDpiForWindow(window),
                text, button, combo, highlighted, focused, disabled, title, add);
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
        if (control == input && message == 0xF && GetWindowTextLengthW(input) == 0 && !composing)
        {
            result = DefSubclassProc(control, message, key, parameter);
            nint dc = GetDC(control);
            if (dc != 0)
            {
                try
                {
                    GetClientRect(control, out Rect field);
                    field.Left += DesktopDip(6);
                    DrawDesktopText(dc, field, "添加待办", false, false, false, false, false);
                }
                finally { ReleaseDC(control, dc); }
            }
            return true;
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
        if (y < DesktopDip(40)) return 2;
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
    [DllImport("user32")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32")] private static extern nint GetFocus();
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("gdi32")] private static extern nint CreateSolidBrush(uint color);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern uint SetBkColor(nint dc, uint color);
}
