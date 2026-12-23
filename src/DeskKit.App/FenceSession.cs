using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;
using DeskKit.Shell.ContextMenu;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal sealed partial class FenceSession : IDisposable
{
    private const string InitialDesktopId = "desktop";

    private sealed class View(DesktopFenceWindow window, ResolvedFence resolved,
        DirectorySource[] sources, string? mappedRoot) : IDisposable
    {
        public DesktopFenceWindow Window { get; } = window;
        public LayoutDisplay Display { get; } = resolved.Display;
        public LayoutDisplay StoredDisplay { get; } = resolved.StoredDisplay;
        public FencePlacement Placement { get; set; } = resolved.Fence;
        public DirectorySource[] Sources { get; set; } = sources;
        public string? MappedRoot { get; } = mappedRoot;
        public bool CanGoBack => MappedRoot is not null && Sources.Length != 0 &&
            !StringComparer.OrdinalIgnoreCase.Equals(MappedRoot, Sources[0].Path);
        public string PresentationTitle => GetTitle(Placement.Title, MappedRoot, CanGoBack ? Sources[0].Path : null);
        private ShellFolderDrop? drop;

        public void SetDropAvailable(bool available)
        {
            if (available && MappedRoot is not null && !Placement.IsCollapsed)
                drop ??= ShellFolderDrop.TryRegister(Window.Hwnd, () => Window.CanAcceptFileDrop ? Sources[0].Path : null);
            else
            {
                drop?.Dispose();
                drop = null;
            }
        }

        public void Dispose()
        {
            SetDropAvailable(false);
            Window.Dispose();
        }
    }

    private readonly nint host;
    private readonly string dataDirectory;
    private readonly bool preview;
    private readonly bool traceFrames;
    private readonly string? previewWallpaper;
    private readonly DirectorySource[] desktop;
    private LayoutStore layout;
    private readonly List<View> views = [];
    private CancellationTokenSource? stopping;
    private DirectoryChangeMonitor? monitor;
    private Task? listener;

    private bool visible = true;

    public string SearchHotkey => layout.SearchHotkey;
    public bool IsVisible => visible;
    public bool DoubleClickEnabled => layout.DoubleClickHideIcons;
    public bool DoubleClickHideWidgets => layout.DoubleClickHideWidgets;

    public void ClearSelection()
    {
        foreach (View view in views)
            view.Window.ClearSelection();
    }

    public void ToggleVisibility()
    {
        visible = !visible;
        foreach (View view in views)
        {
            if (!visible)
                view.SetDropAvailable(false);
            view.Window.SetVisible(visible);
            if (visible)
                view.SetDropAvailable(true);
        }
    }

    public event Action? WindowsChanged;

    public bool HasWindows => views.Count != 0;
    public DesktopFenceWindow? FirstWindow => views.Count == 0 ? null : views[0].Window;

    public FenceSession(nint host, string dataDirectory, DirectorySource[]? sourcesOverride = null, bool traceFrames = false, string? previewWallpaper = null)
    {
        this.host = host;
        this.dataDirectory = Path.GetFullPath(dataDirectory);
        preview = host == 0;
        this.traceFrames = traceFrames;
        this.previewWallpaper = previewWallpaper;
        desktop = sourcesOverride ?? DirectoryCatalog.GetDesktopSources();
        layout = LayoutStore.Load(this.dataDirectory);
        try
        {
            BuildViews();
            StartWatching();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private sealed record ViewState(DirectorySource? Source, int Category, string Search, string? Selection, int HeaderFocus);

    private void BuildViews(Dictionary<(string Display, string Fence, string Tab), ViewState>? previous = null)
    {
        FenceMonitor[] monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            return;
        IReadOnlyList<ResolvedFence> placements = layout.Resolve(monitors.Select(monitor => monitor.Display).ToArray());
        if (layout.SnapshotCount == 0 && !preview)
        {
            FenceMonitor primary = monitors.FirstOrDefault(monitor => monitor.Display.IsPrimary, monitors[0]);
            placements = [new(primary.Display, new FencePlacement(InitialDesktopId, "桌面", DefaultBounds(primary.Display.WorkArea),
                false, true, false, null, "icon_grid", []))];
        }

        var fences = placements.Select(item => item.Fence);
        desktopTab = LayoutStore.DefaultDesktopTab(fences);
        itemOwners = layout.ReadItemOwners(fences);
        unfiled = null;
        projectedDisplay = null;
        categoryIds = null;
        if (placements.Any(fence => fence.Fence.Tabs.Any(tab => LayoutStore.CategoryOf(tab) is not null)))
        {
            classifier = LoadClassifier();
            organizedPaths = layout.ReadOrganizedPaths();
            var primary = monitors.FirstOrDefault(monitor => monitor.Display.IsPrimary, monitors[0]).Display;
            categoryIds = placements.SelectMany(fence => fence.Fence.Tabs)
                .Select(LayoutStore.CategoryOf).OfType<string>().ToHashSet(StringComparer.Ordinal);
            placements = AddUnfiledIcons(primary, placements);
        }
        else if (desktop.Length != 0 && desktopTab is null && placements.Any(p => p.Fence.Tabs.Any(t => !t.IsMappedFolder)))
            placements = AddUnfiledIcons(monitors.FirstOrDefault(m => m.Display.IsPrimary, monitors[0]).Display, placements);
        LayoutTheme globalTheme = layout.Theme;
        foreach (ResolvedFence fence in placements)
        {
            FenceMonitor screen = monitors.First(monitor => monitor.Display.DeviceId == fence.Display.DeviceId);
            FencePlacement placement = fence.Fence;
            var tab = placement.ActiveTab;
            string? mappedRoot = tab is { IsMappedFolder: true } && Path.IsPathFullyQualified(tab.TargetPath)
                ? Path.TrimEndingDirectorySeparator(Path.GetFullPath(tab.TargetPath)) : null;
            DirectorySource[] roots = mappedRoot is not null
                ? [new(DirectorySourceKind.Mapped, mappedRoot)]
                : tab is { IsMappedFolder: true } ? [] : desktop;
            string? currentDirectory = null;
            ViewState? prior = previous?.GetValueOrDefault((fence.Display.DeviceId, placement.Id, tab?.Id ?? "")) ??
                previous?.FirstOrDefault(item => item.Key.Fence == placement.Id && item.Key.Tab == (tab?.Id ?? "")).Value;
            if (prior is null && placement.Id == InitialDesktopId && tab is { IsMappedFolder: false })
                prior = previous?.GetValueOrDefault((fence.Display.DeviceId, InitialDesktopId, ""));
            if (mappedRoot is not null && prior?.Source is { } current)
            {
                if (IsBelow(mappedRoot, current.Path) && Directory.Exists(current.Path))
                {
                    roots = [current];
                    currentDirectory = current.Path;
                }
            }

            var (x, y) = screen.ToScreen(placement.Bounds);
            string title = GetTitle(placement.Title, mappedRoot, currentDirectory);
            bool loose = ReferenceEquals(placement, unfiled);
            var window = new DesktopFenceWindow(host, x, y, placement.Bounds.Width, placement.Bounds.Height, title,
                ReadViewItems(roots, placement), Appearance(globalTheme, placement), FenceIconCommand.LoadAsync,
                placement.ViewMode == "list", placement.IsCollapsed, initiallyVisible: visible, previewWallpaper: previewWallpaper,
                framePresented: traceFrames ? TraceFrame : null, headerActions: !loose, iconsOnly: loose,
                categoryFilters: !loose && mappedRoot is null && LayoutStore.CategoryOf(tab) is null, mappedSearch: mappedRoot is not null);
            var view = new View(window, fence, roots, mappedRoot);
            views.Add(view);
            window.IsLocked = placement.IsLocked;
            window.FileDragRequested += path => RunCommand(window.Hwnd, () =>
            {
                if (preview && traceFrames) Console.WriteLine("ole file drag started");
                bool dropped = DragItem(view, path);
                if (preview && traceFrames) Console.WriteLine($"ole file drag dropped={dropped}");
            });
            if (placement.SortBy == FenceSort.Manual)
                window.ManualOrderCommitted += order => SaveManualFileOrder(view, order);
            window.ItemRenameRequested += path => RunCommand(window.Hwnd, () => RenameItem(window.Hwnd, path));
            window.ItemInvoked += path => OpenItem(view, path);
            window.ItemMenuRequested += (path, screenX, screenY) => RunCommand(window.Hwnd,
                () => FileContextMenu.Show(window.Hwnd, path, screenX, screenY));
            if (loose) continue;
            window.ConfigureRollup(placement.AutoCollapse, placement.EdgeAutoHide, CollapseDelay(placement), layout.EdgeDistance);
            window.CollapseRequested += () => HandleRollupCommand(view, FenceMenuCommand.ToggleCollapse,
                restoreCollapseFocus: window.CollapseActionFocused);
            window.BoundsCommitted = bounds => SaveBounds(view, bounds);
            WireTabs(view);
            if (prior is not null)
            {
                window.RestoreFilter(prior.Category, prior.Search, prior.Selection);
                window.FocusHeaderAction(prior.HeaderFocus);
            }
            window.LockRequested += () => HandleFenceMenuCommand(view, (uint)FenceMenuCommand.LockPosition);
            window.ViewRequested += () => HandleFenceMenuCommand(view,
                (uint)(view.Placement.ViewMode == "list" ? FenceViewOption.Grid : FenceViewOption.List));
            if (mappedRoot is not null)
                window.SearchRequested += () => HandleFenceMenuCommand(view, (uint)FenceMenuCommand.Search);
            window.BackRequested += () => Back(view);
            window.HeaderMenuRequested += (screenX, screenY) => FenceMenu.Show(window.Hwnd, screenX, screenY,
                view.CanGoBack, view.MappedRoot is not null, placement with { CollapseDelayMs = CollapseDelay(placement) }, Appearance(layout.Theme, placement).IconSize);
            window.HeaderCommandRequested += command => HandleFenceMenuCommand(view, command);
            view.SetDropAvailable(visible);
        }
    }

    private static void TraceFrame(long tick, int items, int icons) =>
        Console.WriteLine($"frame tick={tick} items={items} icons={icons}");

    private static string GetTitle(string title, string? mappedRoot, string? currentDirectory) =>
        mappedRoot is null ? title : currentDirectory is null ? $"↗ {title}" : $"↗ {title} · {DirectoryLabel(currentDirectory)}";

    private static bool IsBelow(string root, string candidate)
    {
        string relative = Path.GetRelativePath(root, candidate);
        return relative is not "." and not ".." && !Path.IsPathRooted(relative) &&
            !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private int CollapseDelay(FencePlacement placement) =>
        placement.HasCollapseDelayOverride ? placement.CollapseDelayMs : layout.GlobalCollapseDelay;

    public void ApplyAppearance(LayoutStore next)
    {
        bool edgeChanged = layout.EdgeDistance != next.EdgeDistance;
        bool delayChanged = layout.GlobalCollapseDelay != next.GlobalCollapseDelay;
        layout = next;
        foreach (View view in views)
        {
            view.Window.SetAppearance(Appearance(next.Theme, view.Placement));
            if ((edgeChanged && view.Placement.EdgeAutoHide) || (delayChanged && !view.Placement.HasCollapseDelayOverride))
                view.Window.ConfigureRollup(view.Placement.AutoCollapse, view.Placement.EdgeAutoHide, CollapseDelay(view.Placement), next.EdgeDistance);
        }
    }

    public void ReloadLayout() => ReloadViews(LayoutStore.Load(dataDirectory));

    private void ReloadViews(LayoutStore next, View? resetDirectory = null)
    {
        StopWatching();
        var previous = new Dictionary<(string Display, string Fence, string Tab), ViewState>();
        foreach (View view in views)
        {
            if (view != resetDirectory)
                previous[(view.Display.DeviceId, view.Placement.Id, view.Placement.ActiveTab?.Id ?? "")] =
                    new(view.CanGoBack ? view.Sources[0] : null, view.Window.CategoryFilter, view.Window.SearchFilter, view.Window.SelectedPath, view.Window.FocusedHeaderAction);
        }
        foreach (View view in views) view.Dispose();

        views.Clear();
        layout = next;
        BuildViews(previous);
        WindowsChanged?.Invoke();
        StartWatching();
    }

    private void StartWatching()
    {
        var roots = views.SelectMany(view => view.Sources).Where(root => Directory.Exists(root.Path)).Distinct().ToArray();
        if (roots.Length == 0)
            return;

        try
        {
            var watchedViews = views.Select(view => (view.Window, view.Sources,
                HintDirectory: view.MappedRoot is not null && view.Sources.Length == 1 ? view.Sources[0].Path : null)).ToArray();
            foreach (var view in watchedViews)
                view.Window.ConfigureIconPrefetch(view.HintDirectory, FenceIconCommand.TryPrefetch);
            monitor = new DirectoryChangeMonitor(roots, affected =>
            {
                foreach (var view in watchedViews)
                {
                    if (IncludesChangedSource(view.Sources, affected))
                        view.Window.QueueDirectoryBatchStart();
                }
            }, (path, oldPath) =>
            {
                if (DirectoryCatalog.TryReadEntry(path) is not { } entry || !IsVisibleEntry(entry))
                    return;
                string? parent = Path.GetDirectoryName(path);
                foreach (var view in watchedViews)
                {
                    if (view.HintDirectory is not null && StringComparer.OrdinalIgnoreCase.Equals(view.HintDirectory, parent))
                        view.Window.QueueIconHint(ToFenceItem(entry), oldPath);
                }
            });
            stopping = new CancellationTokenSource();
            foreach (View view in views)
                view.Window.QueueItems(ReadViewItems(view.Sources, view.Placement));
            listener = ListenAsync(monitor, stopping.Token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StopWatching();
            // The last successful snapshot remains visible if a watched folder was removed.
        }
    }

    private void StopWatching()
    {
        stopping?.Cancel();
        monitor?.Dispose();
        listener?.GetAwaiter().GetResult();
        stopping?.Dispose();
        stopping = null;
        monitor = null;
        listener = null;
    }

    private async Task ListenAsync(DirectoryChangeMonitor changes, CancellationToken cancellation)
    {
        try
        {
            await foreach (var batch in changes.ReadChangesAsync(cancellation).ConfigureAwait(false))
            {
                foreach (View view in views)
                {
                    if (IncludesChangedSource(view.Sources, batch))
                        view.Window.QueueItems(ReadViewItems(view.Sources, view.Placement));
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (IOException) { /* Keep the last visible contents if the backing folder is removed. */ }
    }

    private static bool IncludesChangedSource(IReadOnlyList<DirectorySource> sources, IReadOnlyList<DirectorySource> changed) =>
        sources.Any(source => changed.Any(root => root.Kind == source.Kind &&
            StringComparer.OrdinalIgnoreCase.Equals(root.Path, Path.TrimEndingDirectorySeparator(source.Path))));

    internal static FenceItem[] ReadItems(DirectorySource[] sources, bool tolerateUnavailable = true, FencePlacement? placement = null, Func<DirectoryEntry, bool>? include = null)
    {
        var items = new List<DirectoryEntry>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DirectorySource source in sources)
        {
            try
            {
                foreach (var entry in DirectoryCatalog.Read(source))
                {
                    if (IsVisibleEntry(entry) && paths.Add(entry.FullPath) && (include is null || include(entry)))
                        items.Add(entry);
                }
            }
            catch (Exception exception) when (tolerateUnavailable && exception is (IOException or UnauthorizedAccessException))
            {
                // One unavailable root does not hide items from other desktop roots.
            }
        }
        // A single catalog snapshot already has the same ascending name and path tie order.
        if (sources.Length == 1 && (placement is null || placement is { SortBy: FenceSort.Name, Descending: false }))
            return items.Select(ToFenceItem).ToArray();

        return DirectoryEntryOrder.Sort(items, placement?.SortBy ?? FenceSort.Name, placement?.Descending ?? false,
                placement?.ActiveTab?.ManualOrder)
            .Select(ToFenceItem).ToArray();
    }

    private static bool IsVisibleEntry(DirectoryEntry entry) => (entry.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0;

    private static FenceItem ToFenceItem(DirectoryEntry entry) => new(entry.Name, entry.FullPath, entry.Attributes, entry.Length, entry.LastWriteTimeUtc);

    internal static FenceAppearance Appearance(LayoutTheme global, FencePlacement? placement = null)
    {
        LayoutTheme? local = placement?.Theme;
        var theme = (local?.Mode ?? global.Mode)?.ToLowerInvariant() switch
        {
            "light" => FenceTheme.Light,
            "dark" => FenceTheme.Dark,
            "system" => FenceTheme.System,
            _ => FenceTheme.Desktop
        };
        var palette = (local?.Preset ?? global.Preset)?.ToLowerInvariant() switch
        {
            "obsidian" => FencePalette.Obsidian,
            "mist" => FencePalette.Mist,
            "sky" => FencePalette.Sky,
            "sage" => FencePalette.Sage,
            "sand" => FencePalette.Sand,
            "indigo" => FencePalette.Indigo,
            "desktop-gray" => FencePalette.DesktopGray,
            "desktop-red" => FencePalette.DesktopRed,
            "desktop-orange" => FencePalette.DesktopOrange,
            "desktop-green" => FencePalette.DesktopGreen,
            "desktop-cyan" => FencePalette.DesktopCyan,
            "desktop-blue" => FencePalette.DesktopBlue,
            "desktop-purple" => FencePalette.DesktopPurple,
            _ => FencePalette.Default
        };
        return new(theme, palette, placement?.Opacity ?? local?.Opacity ?? global.Opacity,
            placement?.IconSizeOverride ?? local?.IconSize ?? global.IconSize ?? 32, local?.CornerRadius ?? global.CornerRadius ?? (theme == FenceTheme.Desktop || palette >= FencePalette.DesktopGray ? 0 : 8),
            local?.TextSize ?? global.TextSize ?? 12, local?.FontFamily ?? global.FontFamily ?? "default",
            (local?.Material ?? global.Material) == "acrylic" ? FenceMaterial.Acrylic : FenceMaterial.Solid, placement?.GridSpacing ?? 0);
    }

    public void Dispose()
    {
        try
        {
            StopWatching();
        }
        finally
        {
            foreach (View view in views)
                view.Dispose();
            views.Clear();
        }
    }
}
