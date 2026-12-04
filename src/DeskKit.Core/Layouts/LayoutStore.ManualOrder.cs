using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    private const string ManualOrderProperty = "manual_order";

    public bool SetManualFileOrder(string fenceId, string? tabId, IEnumerable<string> directories, IReadOnlyList<string> orderedPaths)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var currentFolders = directories.Select(Path.TrimEndingDirectorySeparator).ToHashSet(comparer);
        var paths = orderedPaths.Where(path => currentFolders.Contains(Path.GetDirectoryName(path) ?? string.Empty))
            .Distinct(comparer).ToArray();
        if (paths.Length == 0) return false;

        bool changed = false;
        foreach (Snapshot snapshot in snapshots)
        {
            if (FindFence(snapshot, fenceId) is not { } fence)
                continue;
            JsonArray tabs = EnsureTabs(fence);
            int index = FindTabIndex(tabs, tabId ?? GetActiveTabId(fence, tabs)!);
            if (index < 0 || tabs[index] is not JsonObject tab)
                continue;
            var previous = ReadManualOrder(tab);
            string[] next = previous.Where(path => !currentFolders.Contains(Path.GetDirectoryName(path) ?? string.Empty))
                .Concat(paths).ToArray();
            if (previous.SequenceEqual(next, comparer))
                continue;
            tab[ManualOrderProperty] = new JsonArray(next.Select(path => (JsonNode?)JsonValue.Create(path)).ToArray());
            changed = true;
        }
        return changed;
    }

    private static IReadOnlyList<string> ReadManualOrder(JsonObject tab)
    {
        if (tab[ManualOrderProperty] is not JsonArray order)
            return [];
        var paths = new List<string>(order.Count);
        foreach (JsonNode? node in order)
            if (node is JsonValue value && value.TryGetValue<string>(out string? path) &&
                path is not null && Path.IsPathFullyQualified(path))
                paths.Add(path);
        return paths;
    }
}
