using System.Drawing;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
    private void WireTabs(DesktopFenceWindow window, LayoutDisplay display, FencePlacement placement)
    {
        window.ConfigureTabs(placement,
            tabId => RunCommand(window.Hwnd, () => SelectTab(display, placement.Id, tabId)),
            (tabId, point) => RunCommand(window.Hwnd, () => DetachTab(display, placement, tabId, point)));
        window.TryDropTitle = point => TryMergeTitle(window, display, placement.Id, point);
    }

    private void SelectTab(LayoutDisplay display, string fenceId, string tabId)
    {
        if (EditLayout(next => next.SetActiveTab(display, fenceId, tabId)))
            views.FirstOrDefault(view => view.Display.DeviceId == display.DeviceId && view.Placement.Id == fenceId)?.Window.FocusTabs();
    }

    private bool TryMergeTitle(DesktopFenceWindow source, LayoutDisplay display, string fenceId, Point drop)
    {
        for (int index = views.Count - 1; index >= 0; index--)
        {
            View target = views[index];
            if (target.Window != source && target.Window.ContainsTitle(drop))
            {
                bool merged = false;
                RunCommand(source.Hwnd, () => merged = EditLayout(next => next.MergeFences(display, fenceId, target.Display, target.Placement.Id)));
                return merged;
            }
        }
        return false;
    }

    private void DetachTab(LayoutDisplay display, FencePlacement source, string tabId, Point drop)
    {
        FenceMonitor[] screens = FenceMonitors.Read();
        FenceMonitor monitor = screens.FirstOrDefault(screen =>
            drop.X >= screen.ScreenX && drop.X < screen.ScreenX + screen.Display.Width &&
            drop.Y >= screen.ScreenY && drop.Y < screen.ScreenY + screen.Display.Height);
        if (monitor.Display is null)
            return;

        LayoutRect origin = monitor.ToLogical(new Rectangle(drop, Size.Empty));
        LayoutRect bounds = source.Bounds with { X = origin.X, Y = origin.Y };
        EditLayout(next => next.DetachTab(display, source.Id, tabId, monitor.Display, bounds));
    }
}
