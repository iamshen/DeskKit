using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace DeskKit.Widgets;

public enum WidgetSyncResult { Empty, Published, Current, RestartToImport, Conflict }

public sealed class WidgetSync(string dataDirectory)
{
    internal const string SharedFolder = "DeskKit-Widgets";
    private static readonly object Gate = new();
    private string CheckpointPath => Path.Combine(dataDirectory, ".widget-sync-checkpoint.json");
    private string PendingPath => Path.Combine(dataDirectory, ".widget-sync-pending.json");
    public bool HasPending => File.Exists(PendingPath);

    public WidgetSyncResult Synchronize(string folder)
    {
        lock (Gate) return Plan(folder, observeOnly: false, default);
    }

    internal WidgetSyncResult Observe(string folder, CancellationToken cancellation)
    {
        lock (Gate)
        {
            cancellation.ThrowIfCancellationRequested();
            return Plan(folder, observeOnly: true, cancellation);
        }
    }

    private WidgetSyncResult Plan(string folder, bool observeOnly, CancellationToken cancellation)
    {
        string shared = VerifyFolder(folder);
        var known = Directory.Exists(shared) ? ReadVersions(shared) : [];
        var parents = known.Values.Select(version => version.Parent).ToHashSet();
        var heads = known.Values.Where(version => !parents.Contains(version.Id)).ToArray();
        if (heads.Length == 0 && known.Count > 0)
            throw new InvalidDataException("轻办公快照的版本关系无效。");

        var checkpoint = Read(CheckpointPath, WidgetSyncJson.Default.SyncCheckpoint);
        if (checkpoint is not null && !SameFolder(checkpoint.Folder, shared))
            checkpoint = null;
        if (observeOnly && heads.Length != 1)
            return heads.Length == 0 ? WidgetSyncResult.Empty : WidgetSyncResult.Conflict;
        if (observeOnly && checkpoint?.Version == heads[0].Id)
            return WidgetSyncResult.Current;
        using var local = new WidgetSnapshot(dataDirectory);
        local.Capture(dataDirectory);

        cancellation.ThrowIfCancellationRequested();
        File.Delete(PendingPath);
        if (heads.Length == 0)
        {
            if (local.Content is null)
                return WidgetSyncResult.Empty;
            Guid saved = Publish(local, shared, null);
            SaveCheckpoint(shared, saved, local.Content);
            return WidgetSyncResult.Published;
        }

        if (heads.Length == 1)
        {
            var newest = heads[0];
            if (local.Content == newest.Content)
            {
                SaveCheckpoint(shared, newest.Id, newest.Content);
                return WidgetSyncResult.Current;
            }
            if (local.Content is null || (checkpoint is { } baseline && baseline.Content == local.Content && IsNewer(newest, baseline.Version, known)))
            {
                Save(PendingPath, new(shared, newest.Id, local.Content), WidgetSyncJson.Default.SyncPending);
                return WidgetSyncResult.RestartToImport;
            }
            if (checkpoint?.Version == newest.Id)
            {
                Guid saved = Publish(local, shared, newest.Id);
                SaveCheckpoint(shared, saved, local.Content);
                return WidgetSyncResult.Published;
            }
        }

        if (!observeOnly && local.Content is not null && !known.Values.Any(version => version.Content == local.Content))
            Publish(local, shared, checkpoint?.Version);
        return WidgetSyncResult.Conflict;
    }

    public void ApplyPending(string? selectedFolder)
    {
        var pending = Read(PendingPath, WidgetSyncJson.Default.SyncPending);
        if (pending is null)
            return;
        if (selectedFolder is null || !SameFolder(pending.Folder, VerifyFolder(selectedFolder)))
        {
            File.Delete(PendingPath);
            return;
        }

        var known = ReadVersions(pending.Folder);
        var parents = known.Values.Select(version => version.Parent).ToHashSet();
        if (!known.ContainsKey(pending.Version) || known.Keys.Count(id => !parents.Contains(id)) != 1 || parents.Contains(pending.Version))
        {
            File.Delete(PendingPath);
            throw new InvalidOperationException("共享目录的快照有新变更。请在设置中重新检查同步。");
        }

        using var imported = new WidgetSnapshot(dataDirectory);
        imported.Extract(PackagePath(pending.Folder, pending.Version), pending.Version);
        using var local = new WidgetSnapshot(dataDirectory);
        local.Capture(dataDirectory);
        if (local.Content != imported.Content)
        {
            if (local.Content != pending.ExpectedContent)
            {
                File.Delete(PendingPath);
                throw new InvalidOperationException("本机数据在登记导入后发生变化，两端版本均已保留。");
            }
            imported.Install(dataDirectory, pending.Version);
        }
        SaveCheckpoint(pending.Folder, pending.Version, imported.Content!);
        File.Delete(PendingPath);
    }

    public static string NormalizeDirectory(string input)
    {
        if (!Path.IsPathFullyQualified(input) || !Directory.Exists(input))
            throw new IOException("请选择现有的本地同步文件夹。");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(input));
    }

    internal static string VerifyFolder(string input)
    {
        string result = Path.Combine(NormalizeDirectory(input), SharedFolder);
        if (Directory.Exists(result) && (File.GetAttributes(result) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("DeskKit 的同步子目录不可为目录链接。");
        return result;
    }

    private static bool SameFolder(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static Dictionary<Guid, SnapshotManifest> ReadVersions(string shared)
    {
        Dictionary<Guid, SnapshotManifest> versions = [];
        foreach (string path in Directory.EnumerateFiles(shared, "snapshot-*.zip"))
        {
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path).AsSpan(9), "N", out Guid id))
                versions.Add(id, WidgetSnapshot.ReadManifest(path, id));
        }
        return versions;
    }

    private static bool IsNewer(SnapshotManifest version, Guid previous, Dictionary<Guid, SnapshotManifest> known)
    {
        HashSet<Guid> visited = [];
        while (version.Parent is Guid parent && visited.Add(parent))
        {
            if (parent == previous)
                return true;
            if (!known.TryGetValue(parent, out version!))
                return false;
        }
        return false;
    }

    private static Guid Publish(WidgetSnapshot local, string shared, Guid? parent)
    {
        Guid version = Guid.NewGuid();
        Directory.CreateDirectory(shared);
        local.Publish(PackagePath(shared, version), new(version, parent, local.Content!, local.Files));
        return version;
    }

    private static string PackagePath(string folder, Guid version) => Path.Combine(folder, $"snapshot-{version:N}.zip");

    private void SaveCheckpoint(string shared, Guid version, string content) =>
        Save(CheckpointPath, new(shared, version, content), WidgetSyncJson.Default.SyncCheckpoint);

    private static T? Read<T>(string path, JsonTypeInfo<T> type)
    {
        try
        {
            using var file = File.OpenRead(path);
            return JsonSerializer.Deserialize(file, type);
        }
        catch (FileNotFoundException) { return default; }
        catch (DirectoryNotFoundException) { return default; }
    }

    private static void Save<T>(string path, T value, JsonTypeInfo<T> type)
    {
        string temp = path + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, value, type);
                stream.Flush(true);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
