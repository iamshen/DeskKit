using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal sealed class FenceSession : IDisposable
{
    private sealed record View(DesktopFenceWindow Window, DirectorySource[] Sources);

    private readonly nint host;
    private readonly DirectorySource[] desktop;
    private readonly LayoutStore layout;
    private readonly List<View> views = [];
    private readonly CancellationTokenSource stopping = new();
    private DirectoryChangeMonitor? monitor;
    private Task? listener;

    public bool HasWindows => views.Count != 0;
    public DesktopFenceWindow? FirstWindow => views.Count == 0 ? null : views[0].Window;

    public FenceSession(nint host, string dataDirectory, DirectorySource[]? sourcesOverride = null)
    {
        this.host = host;
        desktop = sourcesOverride ?? DirectoryCatalog.GetDesktopSources();
        layout = LayoutStore.Load(dataDirectory);
        try
        {
            BuildViews();
            var roots = views.SelectMany(view => view.Sources).Where(root => Directory.Exists(root.Path)).Distinct().ToArray();
            if (roots.Length != 0)
            {
                try
                {
                    monitor = new DirectoryChangeMonitor(roots);
                    foreach (View view in views)
                        view.Window.QueueItems(ReadItems(view.Sources));
                    listener = ListenAsync(monitor, stopping.Token);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    // The last successful snapshot remains visible if a watched folder was removed.
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void BuildViews()
    {
        FenceMonitor[] monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            return;
        IReadOnlyList<ResolvedFence> placements = layout.Resolve(monitors.Select(monitor => monitor.Display).ToArray());
        if (layout.SnapshotCount == 0)
        {
            FenceMonitor primary = monitors.FirstOrDefault(monitor => monitor.Display.IsPrimary, monitors[0]);
            LayoutRect work = primary.Display.WorkArea;
            double width = Math.Min(work.Width, 320);
            double height = Math.Min(work.Height, 450);
            LayoutRect bounds = new(Math.Clamp(100, work.X, work.X + work.Width - width),
                Math.Clamp(80, work.Y, work.Y + work.Height - height), width, height);
            placements = [new(primary.Display, new FencePlacement("desktop", "桌面", bounds, false, true, false, null, "icon_grid", []))];
        }

        LayoutTheme globalTheme = layout.Theme;
        foreach (ResolvedFence fence in placements)
        {
            FenceMonitor screen = monitors.First(monitor => monitor.Display.DeviceId == fence.Display.DeviceId);
            FencePlacement placement = fence.Fence;
            var tab = placement.Tabs.FirstOrDefault();
            DirectorySource[] roots = tab is { IsMappedFolder: true } && Path.IsPathFullyQualified(tab.TargetPath)
                ? [new(DirectorySourceKind.Mapped, Path.TrimEndingDirectorySeparator(Path.GetFullPath(tab.TargetPath)))]
                : tab is { IsMappedFolder: true } ? [] : desktop;
            var (x, y) = screen.ToScreen(placement.Bounds);
            var window = new DesktopFenceWindow(host, x, y, placement.Bounds.Width, placement.Bounds.Height, placement.Title,
                ReadItems(roots), Appearance(globalTheme, placement), ShellFileIcon.Load,
                placement.ViewMode == "list", placement.IsCollapsed);
            views.Add(new(window, roots));
        }
    }

    private async Task ListenAsync(DirectoryChangeMonitor changes, CancellationToken cancellation)
    {
        try
        {
            await foreach (var batch in changes.ReadChangesAsync(cancellation).ConfigureAwait(false))
            {
                foreach (View view in views)
                {
                    if (view.Sources.Any(source => batch.Any(change => change.Kind == source.Kind &&
                        StringComparer.OrdinalIgnoreCase.Equals(change.Path, Path.TrimEndingDirectorySeparator(source.Path)))))
                        view.Window.QueueItems(ReadItems(view.Sources));
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (IOException) { /* Keep the last visible contents if the backing folder is removed. */ }
    }

    internal static FenceItem[] ReadItems(IEnumerable<DirectorySource> sources)
    {
        var items = new List<FenceItem>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DirectorySource source in sources)
        {
            try
            {
                foreach (var entry in DirectoryCatalog.Read(source))
                {
                    if ((entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && paths.Add(entry.FullPath))
                        items.Add(new(entry.Name, entry.FullPath));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // One unavailable root does not hide items from other desktop roots.
            }
        }
        return items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static FenceAppearance Appearance(LayoutTheme global, FencePlacement placement)
    {
        LayoutTheme? local = placement.Theme;
        var theme = (local?.Mode ?? global.Mode)?.ToLowerInvariant() switch
        {
            "light" => FenceTheme.Light,
            "dark" => FenceTheme.Dark,
            _ => FenceTheme.System
        };
        var palette = (local?.Preset ?? global.Preset)?.ToLowerInvariant() switch
        {
            "obsidian" => FencePalette.Obsidian,
            "mist" => FencePalette.Mist,
            "sky" => FencePalette.Sky,
            "sage" => FencePalette.Sage,
            "sand" => FencePalette.Sand,
            "indigo" => FencePalette.Indigo,
            _ => FencePalette.Default
        };
        return new(theme, palette, placement.Opacity ?? local?.Opacity ?? global.Opacity,
            placement.IconSizeOverride ?? local?.IconSize ?? global.IconSize ?? 32);
    }

    public void Dispose()
    {
        stopping.Cancel();
        try
        {
            monitor?.Dispose();
            listener?.GetAwaiter().GetResult();
        }
        finally
        {
            foreach (View view in views)
                view.Window.Dispose();
            stopping.Dispose();
        }
    }
}
