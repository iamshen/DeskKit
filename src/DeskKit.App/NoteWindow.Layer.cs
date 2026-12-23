using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Host.Desktop;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint LayerCommand = 0x1140;
    private const nuint RestoreEditedLayerTimer = 0xD125;
    private const uint EditingLayerCheckInterval = 120;
    private const int StyleIndex = -16;
    private const uint ChildStyle = 0x40000000, PopupStyle = 0x80000000;
    private const uint LayerPositionFlags = 0x31; // SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED.
    private readonly bool desktopHosted;
    private bool embedded, editingInTopLevel;
    private Rect editingBounds;

    private void AddLayerMenu()
    {
        if (!AppendMenuW(GetSystemMenu(window, false), 0, LayerCommand, "便签置顶"))
            throw new Win32Exception();
        UpdateLayerMenu();
    }

    private void UpdateLayerMenu() =>
        CheckMenuItem(GetSystemMenu(window, false), LayerCommand, note.Topmost ? 8u : 0);

    private void ChangeLayer()
    {
        bool topmost = !note.Topmost;
        KillTimer(window, RestoreEditedLayerTimer);
        editingInTopLevel = false;
        try
        {
            ApplyLayer(topmost);
            if (!store.SetTopmost(note.Id, topmost))
            {
                ApplyLayer(note.Topmost);
                return;
            }
        }
        catch
        {
            ApplyLayer(note.Topmost);
            throw;
        }

        note = note with { Topmost = topmost };
        UpdateLayerMenu();
        if (headerPin != 0)
        {
            SetWindowTextW(headerPin, topmost ? "取消便签置顶" : "便签置顶");
            InvalidateRect(headerPin, 0, true);
        }
        Show(true);
    }

    private void ApplyLayer(bool topmost) => ApplyLayer(topmost, desktopHosted && !topmost);

    private void ApplyLayer(bool topmost, bool attachToDesktop)
    {
        if (!GetWindowRect(window, out Rect bounds))
            throw new Win32Exception();
        uint style = unchecked((uint)GetWindowLongPtrW(window, StyleIndex));

        if (attachToDesktop)
        {
            if (!embedded)
            {
                if (!SetWindowPos(window, -2, 0, 0, 0, 0, 0x13))
                    throw new Win32Exception();
                SetWindowStyle((nint)((style & ~PopupStyle) | ChildStyle));
                DesktopManager.AttachDesktopWindow(window);
                embedded = true;
                RefreshLayeredSurface();
            }
            return;
        }

        bool detached = (style & ChildStyle) != 0;
        if (detached)
        {
            Marshal.SetLastPInvokeError(0);
            if (SetParent(window, 0) == 0 && Marshal.GetLastPInvokeError() != 0)
                throw new Win32Exception();
            if (embedded)
                DesktopManager.DetachDesktopWindow(window);
            embedded = false;
            SetWindowStyle((nint)((style & ~ChildStyle) | PopupStyle));
        }

        if (!SetWindowPos(window, topmost ? -1 : -2, bounds.Left, bounds.Top, 0, 0, LayerPositionFlags))
            throw new Win32Exception();
        if (detached) RefreshLayeredSurface();
    }

    private void BeginTopLevelEdit()
    {
        if (!GetWindowRect(window, out editingBounds))
            throw new Win32Exception();
        ApplyLayer(topmost: false, attachToDesktop: false);
        editingInTopLevel = true;
        ShowWindow(window, 5);
        if (GetForegroundWindow() != window)
            SetForegroundWindow(window);
        SetFocus(editor);
        if (GetForegroundWindow() != window || SetTimer(window, RestoreEditedLayerTimer, EditingLayerCheckInterval, 0) == 0)
            RestoreEditedLayer();
    }

    private void RestoreEditedLayer()
    {
        if (IsIconic(window))
        {
            ShowWindow(window, 4); // SW_SHOWNOACTIVATE
            if (!SetWindowPos(window, 0, editingBounds.Left, editingBounds.Top, editingBounds.Right - editingBounds.Left,
                editingBounds.Bottom - editingBounds.Top, 0x14)) // SWP_NOACTIVATE | SWP_NOZORDER.
                throw new Win32Exception();
        }
        ApplyLayer(note.Topmost);
        KillTimer(window, RestoreEditedLayerTimer);
        editingInTopLevel = false;
        if (!IsWindowVisible(window))
            ShowWindow(window, 8);
        Flush();
    }

    private bool ShouldRestoreEditedLayer()
    {
        if (!editingInTopLevel)
            return false;
        nint active = GetForegroundWindow();
        return IsIconic(window) || !IsWindowVisible(window) ||
            active != window && GetAncestor(active, 3) != window; // GA_ROOTOWNER.
    }

    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32")] private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32")] private static extern bool IsWindowVisible(nint hwnd);

    private void SetWindowStyle(nint value)
    {
        Marshal.SetLastPInvokeError(0);
        if (SetWindowLongPtrW(window, StyleIndex, value) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception();
    }

    private void ShowWidgetMenu(nint coordinates)
    {
        int x = unchecked((short)coordinates);
        int y = unchecked((short)(coordinates >> 16));
        if (coordinates == -1)
        {
            if (!GetWindowRect(window, out Rect bounds))
                return;
            x = bounds.Left + Dip(8);
            y = bounds.Top + Dip(24);
        }

        using var menu = new WidgetMenu(window);
        menu.Command(NewNoteCommand);
        menu.Command(AllNotesCommand);
        menu.Divider();
        menu.Command(PreviewBodyCommand);
        AddFormatMenu(menu.Handle);
        CheckFontSize(AddFontSizeMenu(menu.Handle), note.FontSize);
        menu.Command(0x3100);
        menu.Divider();
        menu.Command(OpacityCommand);
        menu.Command(CollapseCommand);
        menu.Command(EdgeAutoHideCommand);
        menu.Command(LayerCommand);
        menu.Command(MonitorCommand);
        menu.Divider();
        menu.WindowActions("此便签");
        menu.Divider();
        menu.Command(0x1100);
        menu.Show(x, y, MenuSwatch);
    }

    [DllImport("user32", SetLastError = true)] private static extern nint SetParent(nint hwnd, nint parent);
    [DllImport("user32")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint hwnd, nint parameters);
}
