namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    private const uint DirectoryIconHint = 0x8045;
    private sealed record IconHint(FenceItem Item, string? OldPath);
    private IconHint? pendingIconHint;
    private string? iconHintDirectory;
    private Func<string, Task<IReadOnlyDictionary<string, FenceIconPixels?>>?>? loadIconAhead;

    public void ConfigureIconPrefetch(string? directory, Func<string, Task<IReadOnlyDictionary<string, FenceIconPixels?>>?> loadAhead)
    {
        iconHintDirectory = directory;
        loadIconAhead = loadAhead;
    }

    public void QueueIconHint(FenceItem item, string? oldPath)
    {
        Interlocked.Exchange(ref pendingIconHint, new(item, oldPath));
        nint window = Hwnd;
        if (window != 0)
            PostMessageW(window, DirectoryIconHint, 0, 0);
    }

    private void PrefetchVisibleIcon()
    {
        var hint = Interlocked.Exchange(ref pendingIconHint, null);
        if (hint is null || !Matches(hint.Item) || !CanAcceptFileDrop || loadIconAhead is null ||
            !StringComparer.OrdinalIgnoreCase.Equals(iconHintDirectory, Path.GetDirectoryName(hint.Item.FullPath)))
            return;

        FenceCells cells = Cells();
        var (first, last) = VisibleItemRange(cells);
        int capacity = cells.VisibleRows * cells.Columns;
        bool fits = first == 0 && scroll == 0 && items.Count < capacity;
        for (int index = first; !fits && index < last; index++)
        {
            string path = items[index].FullPath;
            fits = StringComparer.OrdinalIgnoreCase.Equals(path, hint.Item.FullPath) ||
                first == 0 && scroll == 0 && items.Count == capacity && StringComparer.OrdinalIgnoreCase.Equals(path, hint.OldPath);
        }
        if (fits && icons.TryPrefetch(hint.Item, loadIconAhead) is { } request)
            WatchIconCompletion(request);
    }

    private (int First, int Last) VisibleItemRange(FenceCells cells)
    {
        float offset = Math.Min(scroll, cells.MaximumScroll(items.Count, height * 96f / dpi));
        int first = (int)(offset / cells.RowStride) * cells.Columns;
        int last = first + cells.Columns * (cells.VisibleRows + (offset % cells.RowStride > 0 ? 1 : 0));
        return (first, collapsed ? first : Math.Min(items.Count, last));
    }

    private void WatchIconCompletion(Task pending)
    {
        _ = pending.ContinueWith(_ =>
        {
            nint window = Hwnd;
            if (window != 0)
                PostMessageW(window, IconsReady, 0, 0);
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}
