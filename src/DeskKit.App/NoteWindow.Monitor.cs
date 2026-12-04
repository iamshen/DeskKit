using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint MonitorCommand = 0x1150;
    private bool placingMonitor, selectingMonitor;

    internal bool HasPinnedMonitor => WidgetMonitor.IsPin(note.Bounds.Display);

    private void AddMonitorMenu()
    {
        if (!AppendMenuW(GetSystemMenu(window, false), 0, MonitorCommand, "固定到显示器…"))
            throw new Win32Exception();
        UpdateMonitorMenu();
    }

    private void UpdateMonitorMenu() =>
        CheckMenuItem(GetSystemMenu(window, false), MonitorCommand, HasPinnedMonitor ? 8u : 0);

    private void ChangeMonitor()
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        if (selectingMonitor)
            return;
        selectingMonitor = true;
        try { Try(window, ChooseMonitor); }
        finally { selectingMonitor = false; }
    }

    private void ChooseMonitor()
    {
        WidgetMonitor[] displays = WidgetMonitor.Read();
        if (displays.Length == 0)
            throw new InvalidOperationException("找不到可用的显示器。");
        int? selection = WidgetMonitorPicker.Select(window, "固定便签显示器", displays, note.Bounds.Display);
        if (selection is null || selection > displays.Length || window == 0)
            return;

        string? selectedPin = selection > 0 ? displays[selection.Value - 1].Pin : null;
        displays = WidgetMonitor.Read();
        WidgetMonitor chosen = selectedPin is null ? default : WidgetMonitor.Find(displays, selectedPin);
        if (displays.Length == 0 || selectedPin is not null && chosen.Monitor.Display is null)
            throw new InvalidOperationException("所选显示器已断开，请重新选择。");

        Rectangle before = ReadScreenBounds();
        FenceMonitor current = FenceMonitors.FindForBounds(displays.Select(display => display.Monitor).ToArray(), before);
        if (selection == 0 && !HasPinnedMonitor)
            return;

        FenceMonitor target = selectedPin is not null ? chosen.Monitor : current;
        string key = selectedPin ?? current.Display.DeviceId;
        if (string.Equals(key, note.Bounds.Display, StringComparison.OrdinalIgnoreCase))
            return;

        var placement = selectedPin is not null ? WidgetMonitor.Place(target, current.ToLogical(before)) : before;
        PlaceOnMonitor(placement);
        bool saved = false;
        try
        {
            saved = StoreMonitorBounds(target, key, placement);
            if (saved)
                UpdateMonitorMenu();
        }
        finally
        {
            if (!saved)
                PlaceOnMonitor(before);
        }
    }

    private void SaveCurrentMonitorBounds()
    {
        Rectangle bounds = ReadScreenBounds();
        FenceMonitor target;
        string? pin = note.Bounds.Display;
        if (WidgetMonitor.IsPin(pin))
        {
            target = WidgetMonitor.Find(WidgetMonitor.Read(), pin!).Monitor;
            if (target.Display is null)
                return; // Temporary moves while the target is disconnected leave its saved position intact.
            bounds = WidgetMonitor.Place(target, target.ToLogical(bounds));
            PlaceOnMonitor(bounds);
        }
        else
        {
            FenceMonitor[] displays = FenceMonitors.Read();
            if (displays.Length == 0)
                return;
            target = FenceMonitors.FindForBounds(displays, bounds);
            pin = target.Display.DeviceId;
        }

        StoreMonitorBounds(target, pin, bounds);
    }

    internal void RestorePinnedMonitor(FenceMonitor[] monitors)
    {
        if (!HasPinnedMonitor || monitors.Length == 0 || window == 0)
            return;
        Try(window, () =>
        {
            FenceMonitor target = WidgetMonitor.Resolve(monitors, note.Bounds.Display);
            var bounds = note.Bounds;
            PlaceOnMonitor(WidgetMonitor.Place(target, new LayoutRect(bounds.X, bounds.Y, bounds.Width, bounds.Height)));
        });
    }

    private Rectangle ReadScreenBounds()
    {
        if (!GetWindowRect(window, out Rect bounds))
            throw new Win32Exception();
        return Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    private bool StoreMonitorBounds(FenceMonitor monitor, string? display, Rectangle placement)
    {
        var logical = monitor.ToLogical(placement);
        var bounds = new NoteBounds(display, (int)Math.Round(logical.X), (int)Math.Round(logical.Y),
            (int)Math.Round(logical.Width), (int)Math.Round(logical.Height));
        if (!store.Move(note.Id, bounds))
            return false;
        note = note with { Bounds = bounds };
        return true;
    }

    private void PlaceOnMonitor(Rectangle bounds)
    {
        if (bounds == ReadScreenBounds())
            return;
        var origin = new CursorPoint { X = bounds.X, Y = bounds.Y };
        if (embedded && !ScreenToClient(GetParent(window), ref origin))
            throw new Win32Exception();

        placingMonitor = true;
        try
        {
            rollup.Reset(window);
            if (!SetWindowPos(window, 0, origin.X, origin.Y, bounds.Width, bounds.Height, 0x14))
                throw new Win32Exception();
            Layout();
            ReadPicture();
            ResumeEdgeHide();
        }
        finally { placingMonitor = false; }
    }

    [DllImport("user32")] private static extern nint GetParent(nint hwnd);
    [DllImport("user32", SetLastError = true)] private static extern bool ScreenToClient(nint hwnd, ref CursorPoint point);
}
