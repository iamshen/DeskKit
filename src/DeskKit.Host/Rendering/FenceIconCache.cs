namespace DeskKit.Host.Rendering;

internal sealed class FenceIconCache
{
    private sealed record Loading(FenceItem[] Items, Task<IReadOnlyDictionary<string, FenceIconPixels>> Pixels);
    private sealed record Prefetch(FenceItem Item, Task<IReadOnlyDictionary<string, FenceIconPixels>> Pixels);

    private readonly Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load;
    private readonly Dictionary<FenceItem, FenceIconPixels?> visible = new();
    private readonly HashSet<FenceItem> current = new();
    private Loading? pending;
    private Prefetch? prefetched;
    private bool acceptPrefetch;

    internal FenceIconCache(Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load) => this.load = load;
    internal IReadOnlyDictionary<FenceItem, FenceIconPixels?> Visible => visible;
    internal bool HasCompleted => pending?.Pixels.IsCompleted == true || acceptPrefetch && prefetched?.Pixels.IsCompleted == true;

    internal Task? TryPrefetch(FenceItem item, Func<string, Task<IReadOnlyDictionary<string, FenceIconPixels>>?> loadAhead)
    {
        if (prefetched is not null || pending is not null || visible.ContainsKey(item) || loadAhead(item.FullPath) is not { } task)
            return null;
        prefetched = new(item, task);
        return task;
    }

    internal void AcceptPrefetch(IReadOnlyList<FenceItem> items, int first, int last)
    {
        if (prefetched is not { } hint)
            return;
        for (int index = first; index < last; index++)
        {
            if (items[index] == hint.Item)
            {
                acceptPrefetch = true;
                return;
            }
        }
        DiscardPrefetch();
    }

    internal void DiscardPrefetch()
    {
        prefetched = null;
        acceptPrefetch = false;
    }

    internal Task? Use(IReadOnlyList<FenceItem> items, int first, int last)
    {
        current.Clear();
        for (int index = first; index < last; index++)
            current.Add(items[index]);
        foreach (FenceItem stale in visible.Keys.Where(item => !current.Contains(item)).ToArray())
            visible.Remove(stale);

        Complete(wait: false);
        if (acceptPrefetch && prefetched is { } hint)
        {
            if (current.Contains(hint.Item))
            {
                if (!hint.Pixels.IsCompleted)
                    return null;
                if (hint.Pixels.GetAwaiter().GetResult().TryGetValue(hint.Item.FullPath, out var icon))
                    visible[hint.Item] = icon;
            }
            DiscardPrefetch();
        }
        if (pending is not null)
            return null;

        FenceItem[] missing = current.Where(item => !visible.ContainsKey(item)).ToArray();
        if (missing.Length == 0)
            return null;
        var request = load(missing.Select(item => item.FullPath).ToArray());
        pending = new(missing, request);
        return request;
    }

    internal void Complete(bool wait)
    {
        if (pending is not { } result || (!wait && !result.Pixels.IsCompleted))
            return;

        pending = null;
        var pixels = result.Pixels.GetAwaiter().GetResult();
        foreach (FenceItem item in result.Items)
        {
            if (current.Contains(item))
                visible[item] = pixels.TryGetValue(item.FullPath, out var icon) ? icon : null;
        }
    }
}
