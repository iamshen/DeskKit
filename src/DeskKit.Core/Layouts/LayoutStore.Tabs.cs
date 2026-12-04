using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    private const string ActiveTabProperty = "active_tab_id";
    private const string DetachOriginProperty = "detach_origin";

    public bool AddMappedTab(LayoutDisplay display, string fenceId, string name, string path)
    {
        ValidateDisplay(display);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("映射文件夹需要绝对路径。", nameof(path));
        if (FindAtResolution(display, fenceId) is null)
            return false;

        JsonObject fence = FindFence(GetWritableSnapshotForTabs(display), fenceId)!;
        string id = Guid.NewGuid().ToString("N");
        EnsureTabs(fence).Add((JsonNode)new JsonObject
        {
            ["tab_id"] = id,
            ["name"] = name,
            ["target_path"] = path,
            ["is_mapped_folder"] = true
        });
        fence[ActiveTabProperty] = id;
        return true;
    }

    public bool SetActiveTab(LayoutDisplay display, string fenceId, string tabId)
    {
        ValidateDisplay(display);
        JsonObject? source = FindAtResolution(display, fenceId);
        if (source?["tabs"] is not JsonArray tabs ||
            FindTabIndex(tabs, tabId) < 0 || GetActiveTabId(source, tabs) == tabId)
            return false;

        FindFence(GetWritableSnapshotForTabs(display), fenceId)![ActiveTabProperty] = tabId;
        return true;
    }

    public bool MergeFences(LayoutDisplay sourceDisplay, string sourceId, LayoutDisplay targetDisplay, string targetId)
    {
        ValidateDisplay(sourceDisplay);
        ValidateDisplay(targetDisplay);
        JsonObject? source = FindAtResolution(sourceDisplay, sourceId);
        JsonObject? target = FindAtResolution(targetDisplay, targetId);
        if (source is null || target is null || source == target || IsLocked(source) || IsLocked(target))
            return false;

        Snapshot sourceSnapshot = GetWritableSnapshotForTabs(sourceDisplay);
        Snapshot targetSnapshot = GetWritableSnapshotForTabs(targetDisplay);
        source = FindFence(sourceSnapshot, sourceId)!;
        target = FindFence(targetSnapshot, targetId)!;
        JsonArray targetTabs = EnsureTabs(target);
        JsonObject origin = GetDetachTemplate(source);
        var ids = targetTabs.Select(tab => TabId(tab!)).ToHashSet(StringComparer.Ordinal);
        foreach (JsonObject tab in EnsureTabs(source).Cast<JsonObject>())
        {
            JsonObject moved = (JsonObject)tab.DeepClone();
            string id = TabId(moved);
            while (!ids.Add(id))
                id = Guid.NewGuid().ToString("N");
            moved["tab_id"] = id;
            if (!moved.ContainsKey(DetachOriginProperty))
                moved[DetachOriginProperty] = origin.DeepClone();
            targetTabs.Add((JsonNode)moved);
        }
        sourceSnapshot.Fences.Remove(source);
        return true;
    }

    public bool DetachTab(LayoutDisplay sourceDisplay, string sourceId, string tabId, LayoutDisplay targetDisplay, LayoutRect bounds)
    {
        ValidateDisplay(sourceDisplay);
        ValidateDisplay(targetDisplay);
        ValidateBounds(bounds);
        JsonObject? source = FindAtResolution(sourceDisplay, sourceId);
        if (source?["tabs"] is not JsonArray sourceTabs || sourceTabs.Count < 2 || IsLocked(source))
            return false;
        int index = FindTabIndex(sourceTabs, tabId);
        if (index < 0)
            return false;

        Snapshot sourceSnapshot = GetWritableSnapshotForTabs(sourceDisplay);
        Snapshot targetSnapshot = GetWritableSnapshotForTabs(targetDisplay);
        source = FindFence(sourceSnapshot, sourceId)!;
        sourceTabs = (JsonArray)source["tabs"]!;
        JsonObject tab = (JsonObject)sourceTabs[index]!.DeepClone();
        JsonObject detached = BuildDetachedFence(source, tab, targetSnapshot, bounds.ClampTo(targetDisplay.WorkArea));

        RemoveTabAt(source, sourceTabs, index);
        targetSnapshot.Fences.Add((JsonNode)detached);
        return true;
    }

    public bool RetargetMappedTab(string fenceId, string tabId, string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("映射文件夹需要绝对路径。", nameof(path));
        bool changed = false;
        foreach (Snapshot snapshot in snapshots)
        {
            if (FindFence(snapshot, fenceId)?["tabs"] is not JsonArray tabs) continue;
            int index = FindTabIndex(tabs, tabId);
            if (index < 0 || tabs[index] is not JsonObject tab || !ValueOr(tab["is_mapped_folder"], false, "映射状态")) continue;
            if (!StringComparer.OrdinalIgnoreCase.Equals(RequiredString(tab["target_path"], "标签页路径"), path))
                tab.Remove(ManualOrderProperty);
            tab["target_path"] = path;
            changed = true;
        }
        return changed;
    }

    public bool RemoveMappedTab(string fenceId, string tabId)
    {
        bool removed = false;
        foreach (Snapshot snapshot in snapshots)
        {
            if (FindFence(snapshot, fenceId) is not JsonObject fence || fence["tabs"] is not JsonArray tabs)
                continue;
            int index = FindTabIndex(tabs, tabId);
            if (index < 0 || !ValueOr(tabs[index]!["is_mapped_folder"], false, "映射状态"))
                continue;

            if (tabs.Count == 1)
                snapshot.Fences.Remove(fence);
            else
                RemoveTabAt(fence, tabs, index);
            removed = true;
        }
        return removed;
    }

    private JsonObject? FindAtResolution(LayoutDisplay display, string fenceId) =>
        FindNearest(display.DeviceId, display.Width, display.Height) is Snapshot snapshot ? FindFence(snapshot, fenceId) : null;

    private Snapshot GetWritableSnapshotForTabs(LayoutDisplay display) =>
        MaterializeSnapshot(display, FindNearest(display.DeviceId, display.Width, display.Height));

    private static JsonObject GetDetachTemplate(JsonObject fence)
    {
        var template = (JsonObject)fence.DeepClone();
        template.Remove("tabs");
        template.Remove(ActiveTabProperty);
        return template;
    }

    private static JsonObject BuildDetachedFence(JsonObject source, JsonObject tab, Snapshot target, LayoutRect bounds)
    {
        JsonObject? origin = tab[DetachOriginProperty] as JsonObject;
        JsonObject detached = origin is null ? GetDetachTemplate(source) : (JsonObject)origin.DeepClone();
        string? originalId = origin?["id"] is JsonValue id && id.TryGetValue<string>(out string? value) ? value : null;
        string newId = !string.IsNullOrWhiteSpace(originalId) && FindFence(target, originalId) is null
            ? originalId
            : $"fence-{Guid.NewGuid():N}";
        var rect = detached["rect"] as JsonObject ?? new JsonObject();
        if (rect.Parent is null)
            detached["rect"] = rect;
        WriteRect(rect, bounds);
        detached["id"] = newId;
        string title = ValueOr(origin?["title"], ValueOr(tab["name"], string.Empty, "标签页名称"), "格子标题");
        detached["title"] = string.IsNullOrWhiteSpace(title) ? newId : title;
        detached["is_locked"] = false;
        detached["is_collapsed"] = false;
        tab.Remove(DetachOriginProperty);
        detached["tabs"] = new JsonArray(tab);
        detached[ActiveTabProperty] = TabId(tab);
        return detached;
    }

    private static JsonArray EnsureTabs(JsonObject fence)
    {
        if (fence["tabs"] is JsonArray { Count: > 0 } tabs)
            return tabs;
        string id = RequiredString(fence["id"], "格子 ID");
        tabs = new JsonArray(new JsonObject
        {
            ["tab_id"] = $"tab-{id}",
            ["name"] = ValueOr(fence["title"], id, "格子标题"),
            ["target_path"] = $"desktop://{id}",
            ["is_mapped_folder"] = false
        });
        fence["tabs"] = tabs;
        return tabs;
    }

    private static bool IsLocked(JsonObject fence) => ValueOr(fence["is_locked"], false, "锁定状态");

    private static string? ReadActiveTabId(JsonObject fence) =>
        fence[ActiveTabProperty] is JsonValue active && active.TryGetValue<string>(out string? id) ? id : null;

    private static string? GetActiveTabId(JsonObject fence, JsonArray tabs) =>
        ReadActiveTabId(fence) is string active && FindTabIndex(tabs, active) >= 0 ? active : TabId(tabs[0]!);

    private static void RemoveTabAt(JsonObject fence, JsonArray tabs, int index)
    {
        bool wasActive = GetActiveTabId(fence, tabs) == TabId(tabs[index]!);
        tabs.RemoveAt(index);
        if (wasActive)
            fence[ActiveTabProperty] = TabId(tabs[Math.Min(index, tabs.Count - 1)]!);
    }

    private static string TabId(JsonNode tab) => RequiredString(tab["tab_id"], "标签页 ID");

    private static int FindTabIndex(JsonArray tabs, string id)
    {
        for (int i = 0; i < tabs.Count; i++)
        {
            if (TabId(tabs[i]!) == id)
                return i;
        }
        return -1;
    }
}
