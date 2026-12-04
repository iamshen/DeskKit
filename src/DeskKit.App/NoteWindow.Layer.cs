using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Host.Desktop;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint LayerCommand = 0x1140;
    private const int StyleIndex = -16;
    private const uint ChildStyle = 0x40000000, PopupStyle = 0x80000000;
    private const uint LayerPositionFlags = 0x31; // SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED.
    private readonly bool desktopHosted;
    private bool embedded;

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
        Show(true);
    }

    private void ApplyLayer(bool topmost)
    {
        if (!GetWindowRect(window, out Rect bounds))
            throw new Win32Exception();
        uint style = unchecked((uint)GetWindowLongPtrW(window, StyleIndex));

        if (!topmost && desktopHosted)
        {
            if (!embedded)
            {
                if (!SetWindowPos(window, -2, 0, 0, 0, 0, 0x13))
                    throw new Win32Exception();
                SetWindowStyle((nint)((style & ~PopupStyle) | ChildStyle));
                DesktopManager.AttachDesktopWindow(window);
                embedded = true;
            }
            return;
        }

        if ((style & ChildStyle) != 0)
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
    }

    private void SetWindowStyle(nint value)
    {
        Marshal.SetLastPInvokeError(0);
        if (SetWindowLongPtrW(window, StyleIndex, value) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception();
    }

    private void ShowEmbeddedSystemMenu(nint coordinates)
    {
        if (!embedded)
            return;
        int x = unchecked((short)coordinates);
        int y = unchecked((short)(coordinates >> 16));
        if (coordinates == -1)
        {
            if (!GetWindowRect(window, out Rect bounds))
                return;
            x = bounds.Left + Dip(8);
            y = bounds.Top + Dip(24);
        }

        uint command = TrackPopupMenuEx(GetSystemMenu(window, false), 0x0102, x, y, window, 0);
        if (command != 0)
            SendMessageW(window, 0x112, command, 0);
    }

    [DllImport("user32", SetLastError = true)] private static extern nint SetParent(nint hwnd, nint parent);
    [DllImport("user32")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint hwnd, nint parameters);
}
