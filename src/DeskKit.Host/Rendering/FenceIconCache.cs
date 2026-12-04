namespace DeskKit.Host.Rendering;

internal sealed class FenceIconCache
{
    private readonly Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load;
    private readonly Dictionary<string, FenceIconPixels?> visible = new(StringComparer.OrdinalIgnoreCase);

    internal FenceIconCache(Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels>>> load) => this.load = load;
    internal IReadOnlyDictionary<string, FenceIconPixels?> Visible => visible;

    internal async Task UseAsync(IReadOnlyList<FenceItem> items, int first, int last)
    {
        var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = first; index < last; index++)
            current.Add(items[index].FullPath);
        foreach (string path in visible.Keys.Where(path => !current.Contains(path)).ToArray())
            visible.Remove(path);

        string[] missing = current.Where(path => !visible.ContainsKey(path)).ToArray();
        if (missing.Length != 0)
        {
            var pixels = await load(missing).ConfigureAwait(false);
            foreach (string path in missing)
                visible[path] = pixels.TryGetValue(path, out var icon) ? icon : null;
        }
    }
}
