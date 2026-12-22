using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using DeskKit.Core.Rules;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
    private FencePlacement? unfiled;
    private LayoutDisplay? projectedDisplay;
    private double projectionScale;

    private const double IconColumnWidth = 128;
    private HashSet<string>? categoryIds;

    private IReadOnlyList<ResolvedFence> AddUnfiledIcons(LayoutDisplay display, IReadOnlyList<ResolvedFence> placements)
    {
        var work = display.WorkArea;
        double width = Math.Min(IconColumnWidth, work.Width / 2);
        double right = work.X + work.Width;
        var occupied = placements.Where(p => p.Display == display).Select(p => p.Fence.Bounds).OrderBy(area => area.X);
        double next = work.X;
        double? free = null;
        foreach (var area in occupied)
        {
            if (area.X - next >= width)
                free = area.X - width;
            next = Math.Max(next, area.X + area.Width);
        }
        if (right - next >= width)
            free = right - width;

        if (free is null)
        {
            // An older layout may use every column. Only adjust the runtime projection.
            projectedDisplay = display;
            projectionScale = (work.Width - width) / work.Width;
            placements = placements.Select(item =>
            {
                if (item.Display != display)
                    return item;
                var bounds = item.Fence.Bounds;
                var reduced = bounds with { X = work.X + (bounds.X - work.X) * projectionScale, Width = bounds.Width * projectionScale };
                return item with { Fence = item.Fence with { Bounds = reduced } };
            }).ToArray();
        }

        var column = work with { X = free ?? right - width, Width = width };
        unfiled = new("unfiled", "格外桌面图标", column, false, true, true, null, "icon_grid", []);
        return [.. placements, new(display, unfiled)];
    }

    private DesktopClassifier classifier = DesktopClassifier.Default;
    private HashSet<string> organizedPaths = new(StringComparer.OrdinalIgnoreCase);

    private DesktopClassifier LoadClassifier()
    {
        string path = Path.Combine(dataDirectory, "rules.json");
        try
        {
            using var stream = File.OpenRead(path);
            return DesktopClassifier.Load(stream);
        }
        catch (FileNotFoundException) { return DesktopClassifier.Default; }
        catch (System.Text.Json.JsonException error) { throw new InvalidDataException("rules.json 格式错误。", error); }
    }

    public void ApplyRules(DesktopClassifier updated)
    {
        if (unfiled is null)
            return;
        StopWatching();
        classifier = updated;
        foreach (View view in views)
        {
            if (ReferenceEquals(view.Placement, unfiled) || LayoutStore.CategoryOf(view.Placement.ActiveTab) is not null)
                view.Window.QueueItems(ReadViewItems(view.Sources, view.Placement));
        }
        StartWatching();
    }

    private string? desktopTab;
    private IReadOnlyDictionary<string, string> itemOwners = new Dictionary<string, string>();

    private FenceItem[] ReadViewItems(DirectorySource[] roots, FencePlacement placement)
    {
        if (placement.ActiveTab is { IsMappedFolder: true })
            return ReadItems(roots, placement: placement);

        bool loose = ReferenceEquals(placement, unfiled);
        string? category = LayoutStore.CategoryOf(placement.ActiveTab);
        string tab = LayoutStore.DesktopTabId(placement);
        return ReadItems(roots, placement: loose ? null : placement, include: entry =>
        {
            if (itemOwners.TryGetValue(entry.FullPath, out var owner))
                return !loose && owner == tab;
            if (categoryIds is null)
                return loose || tab == desktopTab;
            if (!loose && category is null) return false;
            string? target = classifier.AutoOrganizeNewFiles || organizedPaths.Contains(entry.FullPath)
                ? classifier.Classify(entry.Name, entry.IsDirectory).TargetFenceId : null;
            return loose ? target is null || !categoryIds.Contains(target) : category == target;
        });
    }

    public bool CanUndoOrganization() => layout.CanUndoOrganization;

    public void UndoOrganization(nint owner) => RunCommand(owner, () =>
    {
        EditLayout(next => next.UndoOrganization());
        TrayIcon.ScheduleIdleReclaim();
    });

    public void Organize(nint owner) => RunCommand(owner, () =>
    {
        var rules = LoadClassifier();
        var monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            throw new InvalidOperationException("未找到可放置格子的屏幕。");
        var display = monitors.FirstOrDefault(monitor => monitor.Display.IsPrimary, monitors[0]).Display;
        Dictionary<string, string> categories = new()
        {
            ["fence-docs-01"] = "文档", ["fence-folders"] = "文件夹", ["fence-images-02"] = "图片",
            ["fence-apps"] = "软件与应用", ["fence-other"] = "其他"
        };
        foreach (string id in rules.TargetIds)
            categories.TryAdd(id, id);
        var files = ReadItems(desktop, tolerateUnavailable: false);
        EditLayout(next => next.RecordOrganization(() =>
        {
            var work = display.WorkArea;
            double reserved = Math.Min(IconColumnWidth, work.Width / 2);
            var area = work with { X = work.X + reserved, Width = work.Width - reserved };
            var obstacles = WidgetBounds(monitors.First(m => m.Display == display)).ToList();
            foreach (var (id, title) in categories)
            {
                var existing = next.Resolve(monitors.Select(m => m.Display).ToArray());
                if (existing.Any(item => item.Fence.Tabs.Any(tab => LayoutStore.CategoryOf(tab) == id)))
                    continue;
                var match = existing.FirstOrDefault(item => item.Fence.Id == id);
                var bounds = match?.Fence.Bounds ?? FencePlacementPolicy.Find(area,
                    obstacles.Concat(existing.Where(item => item.Display == display).Select(item => item.Fence.Bounds)));
                next.EnsureCategory(display, bounds, id, title);
            }
            next.SaveOrganizedPaths(files.Select(file => file.FullPath));
        }));
        TrayIcon.ScheduleIdleReclaim();
    });
}
