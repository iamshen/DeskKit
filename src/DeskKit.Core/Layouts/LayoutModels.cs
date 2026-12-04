namespace DeskKit.Core.Layouts;

public readonly record struct LayoutRect(double X, double Y, double Width, double Height)
{
    internal bool IsValid => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Width) &&
        double.IsFinite(Height) && double.IsFinite(X + Width) && double.IsFinite(Y + Height) &&
        Width > 0 && Height > 0;

    internal LayoutRect ClampTo(LayoutRect workArea)
    {
        double width = Math.Min(Width, workArea.Width);
        double height = Math.Min(Height, workArea.Height);
        return new(
            Math.Clamp(X, workArea.X, workArea.X + (workArea.Width - width)),
            Math.Clamp(Y, workArea.Y, workArea.Y + (workArea.Height - height)),
            width, height);
    }
}

// Resolution is in physical pixels. WorkArea is relative to the monitor's 96 DPI origin.
public sealed record LayoutDisplay(string DeviceId, int Width, int Height, double DpiScale, LayoutRect WorkArea, bool IsPrimary = false);

public sealed record FenceTab(string Id, string Name, string TargetPath, bool IsMappedFolder)
{
    public IReadOnlyList<string> ManualOrder { get; init; } = [];
}

public sealed record LayoutTheme(string? Mode = null, string? Preset = null, double? Opacity = null, int? IconSize = null,
    int? CornerRadius = null, int? TextSize = null, string? FontFamily = null, string? Material = null);

public sealed record FencePlacement(string Id, string Title, LayoutRect Bounds, bool IsCollapsed, bool IsPinned,
    bool IsLocked, double? Opacity, string ViewMode, IReadOnlyList<FenceTab> Tabs, LayoutTheme? Theme = null, int? IconSizeOverride = null)
{
    public int GridSpacing { get; init; }
    public DeskKit.Core.Desktop.FenceSort SortBy { get; init; }
    public bool Descending { get; init; }
    public bool AutoCollapse { get; init; }
    public bool EdgeAutoHide { get; init; }
    public bool HasCollapseDelayOverride { get; init; }
    public int CollapseDelayMs { get; init; } = DefaultCollapseDelayMs;
    public const int DefaultCollapseDelayMs = 500;
    public string? ActiveTabId { get; init; }

    public FenceTab? ActiveTab => Tabs.FirstOrDefault(tab => tab.Id == ActiveTabId) ?? Tabs.FirstOrDefault();
}

public sealed record ResolvedFence(LayoutDisplay Display, FencePlacement Fence)
{
    public LayoutDisplay StoredDisplay { get; init; } = Display;
}
