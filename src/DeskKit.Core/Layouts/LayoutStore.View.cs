namespace DeskKit.Core.Layouts;

public enum FenceViewOption : uint
{
    Grid = 100, List, Small, Medium, Large, ExtraLarge, Name, Time, Type, Size, Ascending, Descending
}

public sealed partial class LayoutStore
{
    public bool SetViewOption(string id, FenceViewOption option)
    {
        var changed = false;
        foreach (var snapshot in snapshots)
        {
            if (FindFence(snapshot, id) is not { } fence)
                continue;
            switch (option)
            {
                case FenceViewOption.Grid: fence["view_mode"] = "icon_grid"; break;
                case FenceViewOption.List: fence["view_mode"] = "list"; break;
                case FenceViewOption.Small: fence["icon_size_override"] = 24; break;
                case FenceViewOption.Medium: fence["icon_size_override"] = 32; break;
                case FenceViewOption.Large: fence["icon_size_override"] = 48; break;
                case FenceViewOption.ExtraLarge: fence["icon_size_override"] = 64; break;
                case FenceViewOption.Name: fence["sort_by"] = "name"; break;
                case FenceViewOption.Time: fence["sort_by"] = "time"; break;
                case FenceViewOption.Type: fence["sort_by"] = "type"; break;
                case FenceViewOption.Size: fence["sort_by"] = "size"; break;
                case FenceViewOption.Ascending: fence["sort_order"] = "asc"; break;
                case FenceViewOption.Descending: fence["sort_order"] = "desc"; break;
                default: throw new ArgumentOutOfRangeException(nameof(option));
            }
            changed = true;
        }
        return changed;
    }
}
