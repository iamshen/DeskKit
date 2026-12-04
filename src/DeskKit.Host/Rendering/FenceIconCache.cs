namespace DeskKit.Host.Rendering;

internal sealed class FenceIconCache
{
    private sealed record Loading(FenceItem[] Items, Task<IReadOnlyDictionary<string, FenceIconPixels?>> Pixels);
    private sealed record Prefetch(FenceItem Item, Task<IReadOnlyDictionary<string, FenceIconPixels?>> Pixels);

    private readonly Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels?>>> load;
    private readonly Dictionary<FenceItem, FenceIconPixels?> visible = new();
    private readonly HashSet<FenceItem> current = new();
    private HashSet<FenceItem>? retrying;
    private Loading? pending;
    private Prefetch? prefetched;
    private bool acceptPrefetch;

    internal FenceIconCache(Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels?>>> load) => this.load = load;
    internal IReadOnlyDictionary<FenceItem, FenceIconPixels?> Visible => visible;
    internal bool HasCompleted => pending?.Pixels.IsCompleted == true || acceptPrefetch && prefetched?.Pixels.IsCompleted == true;

    internal Task? TryPrefetch(FenceItem item, Func<string, Task<IReadOnlyDictionary<string, FenceIconPixels?>>?> loadAhead)
    {
        if (prefetched is not null || pending is not null || current.Contains(item) || loadAhead(item.FullPath) is not { } task)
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

        if (retrying is { } attempts)
        {
            attempts.RemoveWhere(item => !current.Contains(item));
            if (attempts.Count == 0)
                retrying = null;
        }

        Complete(wait: false);
        if (acceptPrefetch && prefetched is { } hint)
        {
            if (current.Contains(hint.Item))
            {
                if (!hint.Pixels.IsCompleted)
                    return null;
                CompleteItem(hint.Item, hint.Pixels.GetAwaiter().GetResult());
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

    internal bool Complete(bool wait)
    {
        if (pending is not { } result || (!wait && !result.Pixels.IsCompleted))
            return false;

        pending = null;
        var pixels = result.Pixels.GetAwaiter().GetResult();
        bool needsRetry = false;
        foreach (FenceItem item in result.Items)
        {
            if (current.Contains(item))
                needsRetry |= CompleteItem(item, pixels);
        }
        return needsRetry;
    }

    private bool CompleteItem(FenceItem item, IReadOnlyDictionary<string, FenceIconPixels?> pixels)
    {
        // The first incomplete response leaves this item eligible for one more request.
        if (!pixels.TryGetValue(item.FullPath, out var icon) && (retrying ??= []).Add(item))
            return true;

        visible[item] = icon;
        retrying?.Remove(item);
        if (retrying?.Count == 0)
            retrying = null;
        return false;
    }
}
