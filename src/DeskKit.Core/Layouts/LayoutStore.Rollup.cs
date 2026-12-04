namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    public bool SetFenceRollup(LayoutDisplay display, string fenceId, bool? collapsed = null, bool? autoCollapse = null,
        bool? edgeAutoHide = null, int? collapseDelayMs = null)
    {
        ValidateDisplay(display);
        if (collapseDelayMs is < 0)
            throw new ArgumentOutOfRangeException(nameof(collapseDelayMs));

        var owner = FindFenceSnapshot(display, fenceId);
        if (owner is null)
            return false;

        foreach (Snapshot snapshot in snapshots)
        {
            if (!DeviceComparer.Equals(snapshot.DeviceId, owner.DeviceId) || FindFence(snapshot, fenceId) is not { } stored)
                continue;
            if (collapsed is bool manual)
                stored["is_collapsed"] = manual;
            if (autoCollapse is bool automatic)
                stored["auto_collapse"] = automatic;
            if (edgeAutoHide is bool edge)
                stored["edge_auto_hide"] = edge;
            if (collapseDelayMs is int delay)
                stored["auto_collapse_delay_ms"] = delay;
        }

        return true;
    }
}
