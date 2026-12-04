using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    private const string CategoryPrefix = "desktop://category/";

    public static string? CategoryOf(FenceTab? tab) =>
        tab is { IsMappedFolder: false } && tab.TargetPath.StartsWith(CategoryPrefix, StringComparison.Ordinal)
            ? tab.TargetPath[CategoryPrefix.Length..] : null;

    private const string UndoProperty = "undo_organization";

    public bool CanUndoOrganization => document[UndoProperty] is JsonObject undo &&
        undo["displays"] is JsonArray && undo["after"] is JsonValue value && value.TryGetValue<string>(out var after) &&
        after == OrganizationDigest();

    public bool RecordOrganization(Action organize)
    {
        var before = new JsonObject { ["displays"] = document["displays"]!.DeepClone() };
        if (document.ContainsKey("organized_paths")) before["organized_paths"] = document["organized_paths"]?.DeepClone();
        string previous = OrganizationDigest();
        organize();
        string after = OrganizationDigest();
        if (previous == after) return false;
        before["after"] = after;
        document[UndoProperty] = before;
        return true;
    }

    public bool UndoOrganization()
    {
        if (!CanUndoOrganization) return false;
        var undo = (JsonObject)document[UndoProperty]!;
        document["displays"] = undo["displays"]!.DeepClone();
        if (undo.ContainsKey("organized_paths")) document["organized_paths"] = undo["organized_paths"]?.DeepClone();
        else document.Remove("organized_paths");
        var restored = ReadSnapshots(document);
        snapshots.Clear();
        snapshots.AddRange(restored);
        document.Remove(UndoProperty);
        return true;
    }

    private string OrganizationDigest()
    {
        string state = document["displays"]!.ToJsonString() + "\n" + document["organized_paths"]?.ToJsonString();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
    }

    public void SaveOrganizedPaths(IEnumerable<string> paths)
    {
        var saved = new JsonArray();
        foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            saved.Add((JsonNode)JsonValue.Create(path)!);
        document["organized_paths"] = saved;
    }

    public HashSet<string> ReadOrganizedPaths() =>
        document["organized_paths"] is JsonArray paths
            ? paths.Select(node => RequiredString(node, "已整理路径")).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new(StringComparer.OrdinalIgnoreCase);

    public void EnsureCategory(LayoutDisplay display, LayoutRect bounds, string id, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        string source = CategoryPrefix + id;
        // A category tab can already live in another fence after a merge or detach.
        if (snapshots.Any(snapshot => snapshot.Fences.OfType<JsonObject>()
            .Any(node => ReadFence(node).Tabs.Any(tab => CategoryOf(tab) == id))))
            return;

        bool attached = false;
        foreach (var snapshot in snapshots)
        {
            if (FindFence(snapshot, id) is not { } fence)
                continue;
            if (fence["tabs"] is not JsonArray tabs)
                fence["tabs"] = tabs = new JsonArray();
            var ordinary = tabs.OfType<JsonObject>().FirstOrDefault(tab =>
                ReadTab(tab) is { IsMappedFolder: false } item && item.TargetPath == $"desktop://{id}");
            if (ordinary is null)
                tabs.Add((JsonNode)new JsonObject { ["tab_id"] = id + "-category", ["name"] = title, ["target_path"] = source });
            else
                ordinary["target_path"] = source;
            attached = true;
        }
        if (!attached)
            AddFence(display, bounds, title, null, id, source);
    }
}
