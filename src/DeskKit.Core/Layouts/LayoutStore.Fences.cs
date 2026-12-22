using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    public bool RenameFence(string id, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        bool changed = false;
        foreach (var snapshot in snapshots)
        {
            if (FindFence(snapshot, id) is not { } fence) continue;
            fence["title"] = title;
            changed = true;
        }
        return changed;
    }

    public FencePlacement AddFence(LayoutDisplay display, LayoutRect bounds, string title, string? mappedDirectory = null)
        => AddFence(display, bounds, title, mappedDirectory, Guid.NewGuid().ToString("N"), null);

    public FencePlacement AddEmptyFence(LayoutDisplay display, LayoutRect bounds, string title)
    {
        string id = Guid.NewGuid().ToString("N");
        return AddFence(display, bounds, title, null, id, $"desktop://manual/{id}");
    }

    public FencePlacement AddInitialDesktopFence(LayoutDisplay display, LayoutRect bounds, string title) =>
        SnapshotCount == 0 ? AddFence(display, bounds, title, null, "desktop", null) :
            throw new InvalidOperationException("桌面初始格子已存在。");

    private FencePlacement AddFence(LayoutDisplay display, LayoutRect bounds, string title, string? mappedDirectory,
        string id, string? virtualSource)
    {
        ValidateDisplay(display);
        ValidateBounds(bounds);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (mappedDirectory is not null && !Path.IsPathFullyQualified(mappedDirectory))
            throw new ArgumentException("映射文件夹需要绝对路径。", nameof(mappedDirectory));

        var tab = new JsonObject
        {
            ["tab_id"] = Guid.NewGuid().ToString("N"),
            ["name"] = title,
            ["target_path"] = mappedDirectory ?? virtualSource ?? $"desktop://{id}",
            ["is_mapped_folder"] = mappedDirectory is not null
        };
        var rect = new JsonObject();
        WriteRect(rect, bounds.ClampTo(display.WorkArea));
        var fence = new JsonObject
        {
            ["id"] = id,
            ["title"] = title,
            ["rect"] = rect,
            ["tabs"] = new JsonArray(tab)
        };

        MaterializeSnapshot(display, FindNearest(display.DeviceId, display.Width, display.Height));
        foreach (var snapshot in snapshots)
        {
            if (DeviceComparer.Equals(snapshot.DeviceId, display.DeviceId))
                snapshot.Fences.Add(fence.DeepClone());
        }

        return ReadFence(fence);
    }

    public bool RemoveFence(string id)
    {
        bool removed = false;
        foreach (var snapshot in snapshots)
            if (FindFence(snapshot, id) is { } fence)
            {
                ReleaseItems(ReadFence(fence));
                removed |= snapshot.Fences.Remove(fence);
            }
        return removed;
    }

    public bool RemoveMappedFence(string fenceId)
    {
        var removed = false;
        foreach (var snapshot in snapshots)
        {
            if (FindFence(snapshot, fenceId) is { } fence && ReadFence(fence).Tabs.Any(tab => tab.IsMappedFolder))
                removed |= snapshot.Fences.Remove(fence);
        }

        return removed;
    }
}
