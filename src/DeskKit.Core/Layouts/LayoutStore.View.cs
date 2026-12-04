using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public enum FenceViewOption : uint
{
    Grid = 100, List, Small, Medium, Large, ExtraLarge, Name, Time, Type, Size, Ascending, Descending,
    SpacingDefault, SpacingFour, SpacingEight, Manual = 150
}

public sealed partial class LayoutStore
{
    public bool SetFenceOpacity(string id, double? value)
    {
        if (value.HasValue && (!double.IsFinite(value.Value) || value is < 0 or > 1))
            throw new ArgumentOutOfRangeException(nameof(value));
        bool changed = false;
        foreach (var snapshot in snapshots)
        {
            if (FindFence(snapshot, id) is not { } fence) continue;
            if (value.HasValue) fence["opacity"] = value.Value;
            else
            {
                fence.Remove("opacity");
                if (fence["theme_override"] is JsonObject theme)
                {
                    theme.Remove("global_opacity");
                    if (theme.Count == 0) fence.Remove("theme_override");
                }
            }
            changed = true;
        }
        return changed;
    }

    public bool SetFencePalette(string id, string? preset)
    {
        bool changed = false;
        foreach (var snapshot in snapshots)
        {
            if (FindFence(snapshot, id) is not { } fence) continue;
            if (fence["theme_override"] is JsonObject theme)
            {
                if (preset is null) theme.Remove("preset");
                else theme["preset"] = preset;
                if (theme.Count == 0) fence.Remove("theme_override");
            }
            else if (preset is null) fence.Remove("theme_override");
            else fence["theme_override"] = new JsonObject { ["preset"] = preset };
            changed = true;
        }
        return changed;
    }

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
                case FenceViewOption.SpacingDefault: fence.Remove("grid_spacing"); break;
                case FenceViewOption.SpacingFour: fence["grid_spacing"] = 4; break;
                case FenceViewOption.SpacingEight: fence["grid_spacing"] = 8; break;
                case FenceViewOption.Name: fence["sort_by"] = "name"; break;
                case FenceViewOption.Time: fence["sort_by"] = "time"; break;
                case FenceViewOption.Type: fence["sort_by"] = "type"; break;
                case FenceViewOption.Size: fence["sort_by"] = "size"; break;
                case FenceViewOption.Manual: fence["sort_by"] = "manual"; break;
                case FenceViewOption.Ascending: fence["sort_order"] = "asc"; break;
                case FenceViewOption.Descending: fence["sort_order"] = "desc"; break;
                default: throw new ArgumentOutOfRangeException(nameof(option));
            }
            changed = true;
        }
        return changed;
    }
}
