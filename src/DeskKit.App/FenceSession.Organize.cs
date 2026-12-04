using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using DeskKit.Core.Rules;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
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
        if (!views.Any(view => LayoutStore.CategoryOf(view.Placement.ActiveTab) is not null))
            return;
        StopWatching();
        classifier = updated;
        foreach (View view in views)
        {
            if (LayoutStore.CategoryOf(view.Placement.ActiveTab) is not null)
                view.Window.QueueItems(ReadViewItems(view.Sources, view.Placement));
        }
        StartWatching();
    }

    private FenceItem[] ReadViewItems(DirectorySource[] roots, FencePlacement placement)
    {
        string? category = LayoutStore.CategoryOf(placement.ActiveTab);
        if (category is null)
            return ReadItems(roots, placement: placement);
        return ReadItems(roots, placement: placement, include: entry =>
            (classifier.AutoOrganizeNewFiles || organizedPaths.Contains(entry.FullPath)) &&
            classifier.Classify(entry.Name, entry.IsDirectory).TargetFenceId == category);
    }

    public bool CanUndoOrganization() => layout.CanUndoOrganization;

    public void UndoOrganization(nint owner) => RunCommand(owner, () => EditLayout(next => next.UndoOrganization()));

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
            int columns = Math.Clamp((int)(work.Width / 260), 1, categories.Count);
            int rows = (categories.Count + columns - 1) / columns;
            double width = Math.Min(320, work.Width / columns);
            double height = Math.Min(450, work.Height / rows);
            int index = 0;
            foreach (var (id, title) in categories)
            {
                var bounds = new LayoutRect(work.X + index % columns * width, work.Y + index / columns * height, width, height);
                next.EnsureCategory(display, bounds, id, title);
                index++;
            }
            next.SaveOrganizedPaths(files.Select(file => file.FullPath));
        }));
    });
}
