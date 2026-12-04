using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    public bool PlaceFence(LayoutDisplay from, LayoutDisplay to, string fenceId, LayoutRect bounds)
    {
        ValidateDisplay(from);
        ValidateDisplay(to);
        ValidateBounds(bounds);
        Snapshot? original = FindFenceSnapshot(from, fenceId);
        if (original is null || FindFence(original, fenceId) is not JsonObject saved)
            return false;
        if (DeviceComparer.Equals(original.DeviceId, to.DeviceId))
            return SetFenceBounds(to, fenceId, bounds);

        if (snapshots.Any(snapshot => DeviceComparer.Equals(snapshot.DeviceId, to.DeviceId) && FindFence(snapshot, fenceId) is not null))
            return false;

        // The live fence belongs to one display; keep independent resolution snapshots on that display.
        var copy = (JsonObject)saved.DeepClone();
        MaterializeSnapshot(to, FindNearest(to.DeviceId, to.Width, to.Height));
        foreach (Snapshot snapshot in snapshots)
        {
            if (DeviceComparer.Equals(snapshot.DeviceId, original.DeviceId))
            {
                if (FindFence(snapshot, fenceId) is { } old)
                    snapshot.Fences.Remove(old);
            }
            else if (DeviceComparer.Equals(snapshot.DeviceId, to.DeviceId))
            {
                var existing = (JsonObject)copy.DeepClone();
                var rect = snapshot.Width == to.Width && snapshot.Height == to.Height ? bounds.ClampTo(to.WorkArea) : bounds;
                WriteRect((JsonObject)existing["rect"]!, rect);
                snapshot.Fences.Add((JsonNode)existing);
            }
        }
        return true;
    }

    public bool SetFenceLocked(LayoutDisplay display, string fenceId, bool locked)
    {
        ValidateDisplay(display);
        var owner = FindFenceSnapshot(display, fenceId);
        if (owner is null)
            return false;

        bool found = false;
        foreach (Snapshot snapshot in snapshots)
        {
            if (!DeviceComparer.Equals(snapshot.DeviceId, owner.DeviceId) || FindFence(snapshot, fenceId) is not { } stored)
                continue;
            stored["is_locked"] = locked;
            found = true;
        }
        return found;
    }

    private Snapshot? FindFenceSnapshot(LayoutDisplay display, string fenceId)
    {
        var nearest = FindNearest(display.DeviceId, display.Width, display.Height);
        return nearest is not null && FindFence(nearest, fenceId) is not null
            ? nearest
            : snapshots.FirstOrDefault(snapshot => FindFence(snapshot, fenceId) is not null);
    }
}
