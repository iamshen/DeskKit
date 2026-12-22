using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    public static string DesktopTabId(FencePlacement fence) => fence.ActiveTab?.Id ?? $"tab-{fence.Id}";

    public static string? DefaultDesktopTab(IEnumerable<FencePlacement> fences)
    {
        string? fallback = null;
        foreach (var fence in fences)
        {
            if (fence.Tabs.Count == 0)
            {
                if (fence.Id == "desktop") return DesktopTabId(fence);
                fallback ??= DesktopTabId(fence);
            }
            foreach (var tab in fence.Tabs)
            {
                if (tab.IsMappedFolder || CategoryOf(tab) is not null) continue;
                if (tab.TargetPath == "desktop://desktop") return tab.Id;
                if (!tab.TargetPath.StartsWith("desktop://manual/", StringComparison.Ordinal))
                    fallback ??= tab.Id;
            }
        }
        return fallback;
    }

    public IReadOnlyDictionary<string, string> ReadItemOwners(IEnumerable<FencePlacement> fences)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (document["item_owners"] is not JsonObject owners) return result;
        // Include inactive tabs so a tab switch cannot duplicate its items on the desktop.
        var available = new HashSet<string>(StringComparer.Ordinal);
        foreach (var fence in fences)
        {
            if (fence.Tabs.Count == 0) available.Add(DesktopTabId(fence));
            foreach (var tab in fence.Tabs)
                if (!tab.IsMappedFolder) available.Add(tab.Id);
        }
        foreach (var (path, node) in owners)
            if (node is JsonValue value && value.TryGetValue<string>(out var id) && available.Contains(id))
                result[path] = id;
        return result;
    }

    public void SetItemOwner(string path, string? tabId)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("需要完整的桌面路径。", nameof(path));
        if (document["item_owners"] is not JsonObject owners)
        {
            if (tabId is null) return;
            document["item_owners"] = owners = new JsonObject();
        }
        string? previous = owners.FirstOrDefault(pair => StringComparer.OrdinalIgnoreCase.Equals(pair.Key, path)).Key;
        if (previous is not null) owners.Remove(previous);
        if (tabId is not null) owners[path] = tabId;
        if (owners.Count == 0) document.Remove("item_owners");
    }

    private void ReleaseItems(FencePlacement fence)
    {
        if (document["item_owners"] is not JsonObject owners) return;
        var ids = fence.Tabs.Select(tab => tab.Id).ToHashSet(StringComparer.Ordinal);
        if (fence.Tabs.Count == 0) ids.Add(DesktopTabId(fence));
        foreach (var (path, node) in owners.ToArray())
            if (node is JsonValue value && value.TryGetValue<string>(out var id) && ids.Contains(id))
                owners.Remove(path);
        if (owners.Count == 0) document.Remove("item_owners");
    }
}
