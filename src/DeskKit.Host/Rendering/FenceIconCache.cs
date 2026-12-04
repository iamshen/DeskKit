namespace DeskKit.Host.Rendering;

internal sealed class FenceIconCache
{
    private sealed record Loading(string[] Paths, Task<IReadOnlyDictionary<string, FenceIconPixels>> Pixels);

    private readonly Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load;
    private readonly Dictionary<string, FenceIconPixels?> visible = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> current = new(StringComparer.OrdinalIgnoreCase);
    private Loading? pending;

    internal FenceIconCache(Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load) => this.load = load;
    internal IReadOnlyDictionary<string, FenceIconPixels?> Visible => visible;
    internal bool HasCompleted => pending?.Pixels.IsCompleted == true;

    internal Task? Use(IReadOnlyList<FenceItem> items, int first, int last)
    {
        current.Clear();
        for (int index = first; index < last; index++)
            current.Add(items[index].FullPath);
        foreach (string path in visible.Keys.Where(path => !current.Contains(path)).ToArray())
            visible.Remove(path);

        Complete(wait: false);
        if (pending is not null)
            return null;

        string[] missing = current.Where(path => !visible.ContainsKey(path)).ToArray();
        if (missing.Length == 0)
            return null;
        var request = load(missing);
        pending = new(missing, request);
        return request;
    }

    internal void Complete(bool wait)
    {
        if (pending is not { } result || (!wait && !result.Pixels.IsCompleted))
            return;

        pending = null;
        var pixels = result.Pixels.GetAwaiter().GetResult();
        foreach (string path in result.Paths)
        {
            if (current.Contains(path))
                visible[path] = pixels.TryGetValue(path, out var icon) ? icon : null;
        }
    }
}
