namespace DeskKit.Host.Rendering;

internal sealed class FenceIconCache
{
    private sealed record Loading(FenceItem[] Items, Task<IReadOnlyDictionary<string, FenceIconPixels>> Pixels);

    private readonly Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load;
    private readonly Dictionary<FenceItem, FenceIconPixels?> visible = new();
    private readonly HashSet<FenceItem> current = new();
    private Loading? pending;

    internal FenceIconCache(Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load) => this.load = load;
    internal IReadOnlyDictionary<FenceItem, FenceIconPixels?> Visible => visible;
    internal bool HasCompleted => pending?.Pixels.IsCompleted == true;

    internal Task? Use(IReadOnlyList<FenceItem> items, int first, int last)
    {
        current.Clear();
        for (int index = first; index < last; index++)
            current.Add(items[index]);
        foreach (FenceItem stale in visible.Keys.Where(item => !current.Contains(item)).ToArray())
            visible.Remove(stale);

        Complete(wait: false);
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
