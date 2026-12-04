using System.Drawing;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
    private void WireTabs(View view)
    {
        DesktopFenceWindow window = view.Window;
        LayoutDisplay display = view.StoredDisplay;
        FencePlacement placement = view.Placement;
        window.ConfigureTabs(placement,
            tabId => RunCommand(window.Hwnd, () => SelectTab(view, tabId)),
            (tabId, point) => RunCommand(window.Hwnd, () => DetachTab(display, placement, tabId, point)));
        window.TryDropTitle = point => TryMergeTitle(window, display, placement.Id, point);
    }

    private void SelectTab(View view, string tabId)
    {
        if (EditLayout(next => next.SetActiveTab(view.StoredDisplay, view.Placement.Id, tabId)))
            FocusFenceTabs(view.Display, view.Placement.Id);
    }

    private void AddMappedTab(View view)
    {
        string? initial = Directory.Exists(view.MappedRoot) ? view.MappedRoot : null;
        if (PickMappedDirectory(view.Window.Hwnd, initial, "选择标签页文件夹") is not { } path)
            return;
        string id = view.Placement.Id;
        if (EditLayout(next =>
        {
            id = EnsureStoredFence(next, view);
            return next.AddMappedTab(view.StoredDisplay, id, DirectoryLabel(path), path);
        }))
            FocusFenceTabs(view.Display, id);
    }

    private void FocusFenceTabs(LayoutDisplay display, string fenceId) =>
        views.FirstOrDefault(view => view.Display.DeviceId == display.DeviceId && view.Placement.Id == fenceId)?.Window.FocusTabs();

    private bool TryMergeTitle(DesktopFenceWindow source, LayoutDisplay display, string fenceId, Point drop)
    {
        for (int index = views.Count - 1; index >= 0; index--)
        {
            View target = views[index];
            if (target.Window != source && target.Window.ContainsTitle(drop))
            {
                bool merged = false;
                RunCommand(source.Hwnd, () => merged = EditLayout(next => next.MergeFences(display, fenceId, target.StoredDisplay, target.Placement.Id)));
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
