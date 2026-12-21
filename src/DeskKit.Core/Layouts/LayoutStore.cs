using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeskKit.Core.Layouts;

public sealed partial class LayoutStore
{
    private const int LayoutVersion = 2;
    private static readonly StringComparer DeviceComparer = StringComparer.OrdinalIgnoreCase;

    private readonly string path;
    private readonly JsonObject document;
    private readonly List<Snapshot> snapshots;
    private byte[]? savedContents;

    private sealed record Snapshot(string DeviceId, int Width, int Height, JsonObject Node, JsonArray Fences);

    private LayoutStore(string path, JsonObject document, byte[]? savedContents)
    {
        this.path = path;
        this.document = document;
        this.savedContents = savedContents;
        snapshots = ReadSnapshots(document);
    }

    public int SnapshotCount => snapshots.Count;
    public LayoutTheme Theme => ReadTheme(document["theme"]) ?? new();

    public string SearchHotkey => document["theme"] is JsonObject theme
        ? ThemeText(theme["search_hotkey"]) ?? "Alt+X" : "Alt+X";

    public void SetGlobalOpacity(double? value)
    {
        if (value is double alpha && (!double.IsFinite(alpha) || alpha is < 0 or > 1))
            throw new ArgumentOutOfRangeException(nameof(value));
        var theme = EditableTheme();
        if (value is null) theme.Remove("global_opacity");
        else theme["global_opacity"] = value.Value;
    }

    public int EdgeDistance => document["theme"] is JsonObject theme &&
        theme["edge_distance_dip"] is JsonValue value && value.TryGetValue<int>(out int distance) && distance is 4 or 8
        ? distance : 1;

    public void SetEdgeDistance(int distance)
    {
        if (distance is not (1 or 4 or 8)) throw new ArgumentOutOfRangeException(nameof(distance));
        EditableTheme()["edge_distance_dip"] = distance;
    }

    public int GlobalCollapseDelay => document["theme"] is JsonObject theme &&
        theme["auto_collapse_delay_ms"] is JsonValue value && value.TryGetValue<int>(out int delay) && delay is 250 or 500 or 1000
        ? delay : FencePlacement.DefaultCollapseDelayMs;

    public void SetGlobalCollapseDelay(int delay)
    {
        if (delay is not (250 or 500 or 1000)) throw new ArgumentOutOfRangeException(nameof(delay));
        EditableTheme()["auto_collapse_delay_ms"] = delay;
    }

    public void SetFontFamily(string family)
    {
        if (family is not ("default" or "Microsoft YaHei UI" or "Consolas")) throw new ArgumentOutOfRangeException(nameof(family));
        EditableTheme()["font_family"] = family;
    }

    public void SetTextSize(int size)
    {
        if (size is not (12 or 14 or 16)) throw new ArgumentOutOfRangeException(nameof(size));
        EditableTheme()["text_size"] = size;
    }

    public void SetCornerRadius(int? radius)
    {
        if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius));
        if (radius is null) EditableTheme().Remove("corner_radius");
        else EditableTheme()["corner_radius"] = radius.Value;
    }

    public void SetGlobalPalette(string? preset)
    {
        var theme = EditableTheme();
        if (preset is null) theme.Remove("preset");
        else theme["preset"] = preset;
    }

    public void SetGlobalIconSize(int size)
    {
        if (size is not (24 or 32 or 48 or 64)) throw new ArgumentOutOfRangeException(nameof(size));
        EditableTheme()["icon_size"] = size;
    }

    public void SetMaterial(string material)
    {
        if (material is not ("acrylic" or "solid")) throw new ArgumentOutOfRangeException(nameof(material));
        EditableTheme()["material"] = material;
    }

    public void SetThemeMode(string mode)
    {
        if (mode is not ("system" or "light" or "dark" or "desktop")) throw new ArgumentOutOfRangeException(nameof(mode));
        EditableTheme()["mode"] = mode;
    }

    private JsonObject EditableTheme()
    {
        if (document["theme"] is JsonValue legacy && legacy.TryGetValue<string>(out var preset))
            document["theme"] = new JsonObject { ["preset"] = preset };
        if (document["theme"] is null) document["theme"] = new JsonObject();
        return AsObject(document["theme"], "主题");
    }

    public void SetSearchHotkey(string hotkey)
    {
        if (document["theme"] is null) document["theme"] = new JsonObject();
        AsObject(document["theme"], "主题")["search_hotkey"] = hotkey;
    }

    public bool DoubleClickHideIcons => document["theme"] is JsonObject theme
        ? ValueOr(theme["double_click_hide_icons"], true, "桌面双击开关")
        : true;

    public void SetDoubleClickHideIcons(bool enabled) => EditableTheme()["double_click_hide_icons"] = enabled;

    public bool DoubleClickHideWidgets => document["theme"] is JsonObject theme &&
        ValueOr(theme["double_click_hide_widgets"], false, "双击时隐藏轻办公组件");

    public void SetDoubleClickHideWidgets(bool enabled) => EditableTheme()["double_click_hide_widgets"] = enabled;

    public static LayoutStore Load(string dataDirectory)
    {
        string path = Path.GetFullPath(Path.Combine(dataDirectory, "layout.json"));
        byte[]? bytes = ReadExistingFile(path);
        try
        {
            if (bytes is null)
                return new(path, new JsonObject { ["version"] = LayoutVersion, ["displays"] = new JsonArray() }, null);

            ReadOnlySpan<byte> json = bytes;
            if (json is [0xEF, 0xBB, 0xBF, ..])
                json = json[3..];
            return new(path, AsObject(JsonNode.Parse(json), "根对象"), bytes);
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or ArgumentException)
        {
            throw new InvalidDataException($"无法读取布局文件“{path}”。{exception.Message}", exception);
        }
    }

    public IReadOnlyList<ResolvedFence> Resolve(IReadOnlyList<LayoutDisplay> displays)
    {
        if (displays.Count == 0)
            return [];

        foreach (LayoutDisplay display in displays)
            ValidateDisplay(display);
        LayoutDisplay primary = displays.FirstOrDefault(display => display.IsPrimary) ?? displays[0];
        var connected = new HashSet<string>(DeviceComparer);
        var visibleIds = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<ResolvedFence>();

        foreach (LayoutDisplay display in displays)
        {
            if (!connected.Add(display.DeviceId))
                throw new ArgumentException("显示器设备标识重复。", nameof(displays));
            if (FindNearest(display.DeviceId, display.Width, display.Height) is not Snapshot snapshot)
                continue;

            foreach (JsonNode? node in snapshot.Fences)
            {
                FencePlacement fence = ReadFence((JsonObject)node!);
                results.Add(new(display, fence with { Bounds = fence.Bounds.ClampTo(display.WorkArea) }));
                visibleIds.Add(fence.Id);
            }
        }

        foreach (string device in snapshots.Select(snapshot => snapshot.DeviceId).Distinct(DeviceComparer))
        {
            if (connected.Contains(device))
                continue;

            Snapshot snapshot = FindNearest(device, primary.Width, primary.Height)!;
            LayoutDisplay storedDisplay = primary with { DeviceId = device, Width = snapshot.Width, Height = snapshot.Height };
            foreach (JsonNode? node in snapshot.Fences)
            {
                FencePlacement fence = ReadFence((JsonObject)node!);
                if (visibleIds.Add(fence.Id))
                    results.Add(new(primary, fence with { Bounds = fence.Bounds.ClampTo(primary.WorkArea) })
                        { StoredDisplay = storedDisplay });
            }
        }

        return results;
    }

    // Edit an existing fence on a connected display, materializing its new resolution when needed.
    public bool SetFenceBounds(LayoutDisplay display, string fenceId, LayoutRect bounds)
    {
        ValidateDisplay(display);
        ValidateBounds(bounds);
        Snapshot? snapshot = FindNearest(display.DeviceId, display.Width, display.Height);
        if (snapshot is null || FindFence(snapshot, fenceId) is null)
            return false;

        Snapshot current = MaterializeSnapshot(display, snapshot);
        var fence = FindFence(current, fenceId)!;
        WriteRect((JsonObject)fence["rect"]!, bounds.ClampTo(display.WorkArea));
        return true;
    }

    private Snapshot MaterializeSnapshot(LayoutDisplay display, Snapshot? nearest)
    {
        if (nearest is not null && nearest.Width == display.Width && nearest.Height == display.Height)
            return nearest;

        var node = nearest is null
            ? new JsonObject { ["device_id"] = display.DeviceId, ["resolution"] = new JsonObject(), ["fences"] = new JsonArray() }
            : (JsonObject)nearest.Node.DeepClone();
        var resolution = (JsonObject)node["resolution"]!;
        resolution["width"] = display.Width;
        resolution["height"] = display.Height;
        node["dpi_scale"] = display.DpiScale;
        var fences = (JsonArray)node["fences"]!;
        foreach (JsonNode? fence in fences)
        {
            var rect = (JsonObject)fence!["rect"]!;
            WriteRect(rect, ReadRect(rect).ClampTo(display.WorkArea));
        }

        var current = new Snapshot(display.DeviceId, display.Width, display.Height, node, fences);
        ((JsonArray)document["displays"]!).Add((JsonNode)node);
        snapshots.Add(current);
        return current;
    }

    // Edit a saved snapshot without requiring the corresponding monitor to be connected.
    public bool SetFenceBounds(string deviceId, int width, int height, string fenceId, LayoutRect bounds)
    {
        ValidateBounds(bounds);
        Snapshot? snapshot = snapshots.Find(item => DeviceComparer.Equals(item.DeviceId, deviceId) &&
            item.Width == width && item.Height == height);
        if (snapshot is null || FindFence(snapshot, fenceId) is not JsonObject fence)
            return false;

        WriteRect((JsonObject)fence["rect"]!, bounds);
        return true;
    }

    public void Save()
    {
        string key = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        string prefix = OperatingSystem.IsWindows() ? @"Global\" : string.Empty;
        using var writerLock = new Mutex(false, prefix + "DeskKit.Layout." + hash);
        if (!AcquireWriter(writerLock))
            throw new IOException($"布局文件“{path}”正在保存。");

        try
        {
            SaveLocked();
        }
        finally
        {
            writerLock.ReleaseMutex();
        }
    }

    private void SaveLocked()
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
            document.WriteTo(writer);
        byte[] bytes = buffer.ToArray();

        string pending = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        bool ownsPending = false;
        try
        {
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsPending = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            byte[]? current = ReadExistingFile(path);
            if ((current is null) != (savedContents is null) || !current.AsSpan().SequenceEqual(savedContents))
                throw new IOException($"布局文件“{path}”已在加载后更改，请重新加载。");

            if (current is null)
                File.Move(pending, path);
            else
                File.Replace(pending, path, destinationBackupFileName: null);
            ownsPending = false;
            savedContents = bytes;
        }
        finally
        {
            if (ownsPending)
                File.Delete(pending);
        }
    }

    internal static Mutex CreateWriterLock(string path)
    {
        string key = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        string prefix = OperatingSystem.IsWindows() ? @"Global" : string.Empty;
        return new Mutex(false, prefix + "DeskKit.Layout." + hash);
    }

    internal JsonObject BackupDocument() => (JsonObject)document.DeepClone();

    internal static void ValidateBackup(JsonObject document)
    {
        var layout = new LayoutStore(string.Empty, document, null);
        _ = layout.DoubleClickHideIcons;
        _ = layout.DoubleClickHideWidgets;
        _ = layout.ReadOrganizedPaths();
    }

    internal static bool AcquireWriter(Mutex writerLock)
    {
        try
        {
            return writerLock.WaitOne(TimeSpan.FromSeconds(2));
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private static byte[]? ReadExistingFile(string layoutPath)
    {
        try
        {
            return File.ReadAllBytes(layoutPath);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private Snapshot? FindNearest(string deviceId, int width, int height)
    {
        Snapshot? nearest = null;
        long distance = long.MaxValue;
        foreach (Snapshot snapshot in snapshots)
        {
            if (!DeviceComparer.Equals(snapshot.DeviceId, deviceId))
                continue;
            long difference = Math.Abs((long)snapshot.Width - width) + Math.Abs((long)snapshot.Height - height);
            if (difference < distance)
            {
                nearest = snapshot;
                distance = difference;
            }
        }
        return nearest;
    }

    private static JsonObject? FindFence(Snapshot snapshot, string id) =>
        snapshot.Fences.Cast<JsonObject>().FirstOrDefault(fence => Value<string>(fence["id"], "格子 ID") == id);

    private static List<Snapshot> ReadSnapshots(JsonObject root)
    {
        if (Value<int>(root["version"], "版本") != LayoutVersion)
            throw new InvalidDataException("不支持此布局版本。");

        var result = new List<Snapshot>();
        var resolutions = new Dictionary<string, HashSet<(int Width, int Height)>>(DeviceComparer);
        foreach (JsonNode? node in AsArray(root["displays"], "显示器列表"))
        {
            JsonObject display = AsObject(node, "显示器快照");
            string deviceId = RequiredString(display["device_id"], "显示器设备标识");
            JsonObject resolution = AsObject(display["resolution"], "物理分辨率");
            int width = Value<int>(resolution["width"], "分辨率宽度");
            int height = Value<int>(resolution["height"], "分辨率高度");
            if (width <= 0 || height <= 0)
                throw new InvalidDataException("分辨率宽度和高度必须为正数。");
            if (!resolutions.TryGetValue(deviceId, out var sizes))
                resolutions.Add(deviceId, sizes = []);
            if (!sizes.Add((width, height)))
                throw new InvalidDataException("同一设备的分辨率快照重复。");

            JsonArray fences = AsArray(display["fences"], "格子列表");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonNode? fence in fences)
            {
                if (!ids.Add(ReadFence(AsObject(fence, "格子对象")).Id))
                    throw new InvalidDataException("同一快照中的格子 ID 重复。");
            }
            result.Add(new(deviceId, width, height, display, fences));
        }
        return result;
    }

    private static FencePlacement ReadFence(JsonObject fence)
    {
        string id = RequiredString(fence["id"], "格子 ID");
        LayoutRect rect = ReadRect(AsObject(fence["rect"], "格子矩形"));
        if (!rect.IsValid)
            throw new InvalidDataException("格子位置必须有限，宽度和高度必须为正数。");
        double? opacity = fence["opacity"] is JsonNode opacityNode ? Value<double>(opacityNode, "透明度") : null;
        if (opacity is double value && (!double.IsFinite(value) || value is < 0 or > 1))
            throw new InvalidDataException("格子透明度须在 0 到 1 之间。");

        FenceTab[] tabs = fence["tabs"] is JsonNode tabNodes
            ? AsArray(tabNodes, "标签页列表").Select(node => ReadTab(AsObject(node, "标签页"))).ToArray()
            : [];
        int collapseDelayMs = ValueOr(fence["auto_collapse_delay_ms"], FencePlacement.DefaultCollapseDelayMs, "折叠延迟");
        if (collapseDelayMs < 0)
            throw new InvalidDataException("格子折叠延迟不能为负数。");

        return new FencePlacement(id, ValueOr(fence["title"], id, "格子标题"), rect,
            ValueOr(fence["is_collapsed"], false, "卷帘状态"), ValueOr(fence["is_pinned"], false, "固定状态"),
            ValueOr(fence["is_locked"], false, "锁定状态"), opacity, ValueOr(fence["view_mode"], "icon_grid", "视图模式"), tabs, ReadTheme(fence["theme_override"]), ReadIconSize(fence["icon_size_override"]))
        {
            GridSpacing = fence["grid_spacing"] is JsonValue gap && gap.TryGetValue<int>(out int spacing) && spacing is 4 or 8 ? spacing : 0,
            AutoCollapse = ValueOr(fence["auto_collapse"], false, "自动折叠"),
            EdgeAutoHide = ValueOr(fence["edge_auto_hide"], false, "贴边自动隐藏"),
            CollapseDelayMs = collapseDelayMs,
            HasCollapseDelayOverride = fence["auto_collapse_delay_ms"] is not null,
            SortBy = ValueOr(fence["sort_by"], "name", "排序字段") switch
            {
                "time" => Desktop.FenceSort.Time,
                "size" => Desktop.FenceSort.Size,
                "type" => Desktop.FenceSort.Type,
                "manual" => Desktop.FenceSort.Manual,
                _ => Desktop.FenceSort.Name
            },
            Descending = ValueOr(fence["sort_order"], "asc", "排序方向") == "desc",
            ActiveTabId = ReadActiveTabId(fence)
        };
    }

    private static LayoutTheme? ReadTheme(JsonNode? node)
    {
        if (node is JsonValue preset && preset.TryGetValue<string>(out var name))
            return new(Preset: name);
        if (node is not JsonObject theme)
            return null;
        double? opacity = theme["global_opacity"] is JsonValue alpha && alpha.TryGetValue<double>(out double value) &&
            double.IsFinite(value) && value is >= 0 and <= 1 ? value : null;
        return new(ThemeText(theme["mode"]), ThemeText(theme["preset"]), opacity, ReadIconSize(theme["icon_size"]),
            theme["corner_radius"] is JsonValue number && number.TryGetValue<int>(out int radius) && radius >= 0 ? radius : null,
            theme["text_size"] is JsonValue font && font.TryGetValue<int>(out int size) && size is 12 or 14 or 16 ? size : null,
            ThemeText(theme["font_family"]) is string family && family is "default" or "Microsoft YaHei UI" or "Consolas" ? family : null,
            ThemeText(theme["material"]));
    }

    private static string? ThemeText(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int? ReadIconSize(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out int size) && size is 24 or 32 or 48 or 64 ? size : null;

    private static FenceTab ReadTab(JsonObject tab) => new(RequiredString(tab["tab_id"], "标签页 ID"),
        ValueOr(tab["name"], string.Empty, "标签页名称"), RequiredString(tab["target_path"], "标签页路径"),
        ValueOr(tab["is_mapped_folder"], false, "映射状态"))
    {
        ManualOrder = ReadManualOrder(tab)
    };

    private static void ValidateDisplay(LayoutDisplay display)
    {
        if (string.IsNullOrWhiteSpace(display.DeviceId) || display.Width <= 0 || display.Height <= 0 ||
            !double.IsFinite(display.DpiScale) || display.DpiScale <= 0 || !display.WorkArea.IsValid)
            throw new ArgumentException("显示器的设备、分辨率、DPI 或工作区无效。", nameof(display));
    }

    private static void ValidateBounds(LayoutRect bounds)
    {
        if (!bounds.IsValid)
            throw new ArgumentException("格子位置必须有限，宽度和高度必须为正数。", nameof(bounds));
    }

    private static LayoutRect ReadRect(JsonObject rect) => new(Value<double>(rect["x"], "横坐标"),
        Value<double>(rect["y"], "纵坐标"), Value<double>(rect["width"], "格子宽度"), Value<double>(rect["height"], "格子高度"));

    private static void WriteRect(JsonObject rect, LayoutRect bounds)
    {
        rect["x"] = bounds.X;
        rect["y"] = bounds.Y;
        rect["width"] = bounds.Width;
        rect["height"] = bounds.Height;
    }

    private static string RequiredString(JsonNode? node, string field) =>
        Value<string>(node, field) is string text && !string.IsNullOrWhiteSpace(text)
            ? text
            : throw new InvalidDataException($"{field}不能为空。");

    private static T ValueOr<T>(JsonNode? node, T fallback, string field) => node is null ? fallback : Value<T>(node, field);

    private static T Value<T>(JsonNode? node, string field) =>
        node is JsonValue value && value.TryGetValue<T>(out T? result) && result is not null
            ? result
            : throw new InvalidDataException($"{field}的值无效。");

    private static JsonObject AsObject(JsonNode? node, string field) =>
        node as JsonObject ?? throw new InvalidDataException($"{field}必须为对象。");

    private static JsonArray AsArray(JsonNode? node, string field) =>
        node as JsonArray ?? throw new InvalidDataException($"{field}必须为数组。");
}
