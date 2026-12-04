using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

internal sealed record SnapshotFile(string Name, string Sha256);
internal sealed record SnapshotManifest(Guid Id, Guid? Parent, string Content, SnapshotFile[] Files);
internal sealed record SyncCheckpoint(string Folder, Guid Version, string Content);
internal sealed record SyncPending(string Folder, Guid Version, string? ExpectedContent);

[JsonSerializable(typeof(SnapshotManifest))]
[JsonSerializable(typeof(SyncCheckpoint))]
[JsonSerializable(typeof(SyncPending))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class WidgetSyncJson : JsonSerializerContext;

internal sealed class WidgetSnapshot : IDisposable
{
    private const string Database = "deskkit.db";
    private const string Manifest = "manifest.json";
    private readonly string scratch;

    public string DatabasePath => Path.Combine(scratch, Database);
    public string? Content { get; private set; }
    public SnapshotFile[] Files { get; private set; } = [];

    public WidgetSnapshot(string dataDirectory)
    {
        string enclosing = Path.GetFullPath(dataDirectory);
        scratch = Path.Combine(enclosing, $".widget-sync-{Guid.NewGuid():N}");
        Directory.CreateDirectory(scratch);
    }

    public void Capture(string dataDirectory)
    {
        string database = WidgetDatabase.PathAt(dataDirectory);
        if (!File.Exists(database))
            return;

        using (var source = Connect(database, SqliteOpenMode.ReadOnly))
        using (var copy = Connect(DatabasePath, SqliteOpenMode.ReadWriteCreate))
        {
            source.BackupDatabase(copy);
            using var standalone = copy.CreateCommand();
            standalone.CommandText = "PRAGMA journal_mode=DELETE";
            if (standalone.ExecuteScalar() is not "delete")
                throw new IOException("无法将备份保存为独立 SQLite 文件。");
        }

        if (!ReadContents(out string[] pictures, out string contents))
            return;
        var captured = new List<SnapshotFile> { new(Database, Hash(DatabasePath)) };
        foreach (string picture in pictures)
        {
            string destination = EntryPath(picture);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(Path.Combine(dataDirectory, picture), destination, false);
            captured.Add(new(picture, Hash(destination)));
        }
        Files = [.. captured];
        Content = ContentHash(contents, Files);
    }

    public void Publish(string path, SnapshotManifest manifest)
    {
        string staged = path + ".partial";
        using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    using (var descriptor = zip.CreateEntry(Manifest).Open())
                        JsonSerializer.Serialize(descriptor, manifest, WidgetSyncJson.Default.SnapshotManifest);
                    foreach (var file in Files)
                        zip.CreateEntryFromFile(EntryPath(file.Name), file.Name, CompressionLevel.Fastest);
                }
                stream.Flush(true);
            }
            catch
            {
                stream.Dispose();
                File.Delete(staged);
                throw;
            }
        }
        try { File.Move(staged, path); }
        finally { File.Delete(staged); }
    }

    public static SnapshotManifest ReadManifest(string path, Guid expected)
    {
        using var stream = File.OpenRead(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        return ReadManifest(zip, expected);
    }

    private static SnapshotManifest ReadManifest(ZipArchive zip, Guid expected)
    {
        var entry = zip.GetEntry(Manifest);
        if (entry is null || entry.Length > 4 * 1024 * 1024)
            throw new InvalidDataException("轻办公快照缺少有效清单。");
        using var stream = entry.Open();
        var descriptor = JsonSerializer.Deserialize(stream, WidgetSyncJson.Default.SnapshotManifest);
        if (descriptor is null || descriptor.Id != expected || descriptor.Parent == expected || descriptor.Content is not { Length: 64 } ||
            descriptor.Files is not { Length: > 0 } || descriptor.Files.Any(file => file is null || file.Sha256 is not { Length: 64 }) ||
            descriptor.Files[0].Name != Database || descriptor.Files.Skip(1).Any(file => !IsImage(file.Name)))
            throw new InvalidDataException("轻办公快照清单无效。");
        string[] names = descriptor.Files.Select(file => file.Name).ToArray();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length || zip.Entries.Count != names.Length + 1)
            throw new InvalidDataException("轻办公快照存在重复或未知文件。");
        return descriptor;
    }

    public void Extract(string path, Guid expected)
    {
        using var stream = File.OpenRead(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var descriptor = ReadManifest(zip, expected);
        foreach (var file in descriptor.Files)
        {
            var entry = zip.GetEntry(file.Name) ?? throw new InvalidDataException("轻办公快照文件不完整。");
            string destination = EntryPath(file.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            entry.ExtractToFile(destination);
            if (!string.Equals(Hash(destination), file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("轻办公快照文件的校验值不匹配。");
        }

        using (var database = Connect(DatabasePath, SqliteOpenMode.ReadOnly))
        using (var check = database.CreateCommand())
        {
            check.CommandText = "PRAGMA quick_check";
            if (check.ExecuteScalar() is not "ok")
                throw new InvalidDataException("轻办公快照数据库未通过完整性检查。");
        }
        if (!ReadContents(out string[] images, out string contents) ||
            !images.SequenceEqual(descriptor.Files.Skip(1).Select(file => file.Name), StringComparer.Ordinal) ||
            ContentHash(contents, descriptor.Files) != descriptor.Content)
            throw new InvalidDataException("轻办公快照数据与文件清单不一致。");
        Content = descriptor.Content;
        Files = descriptor.Files;
    }

    public void Install(string directory, Guid version, WidgetSnapshot previous, SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "ATTACH DATABASE $path AS incoming";
        command.Parameters.AddWithValue("$path", DatabasePath);
        command.ExecuteNonQuery();
        command.Parameters.Clear();

        command.CommandText = NoteStore.Schema + TodoStore.Schema + CalendarStore.Schema +
            TodoStore.ReminderSchema + CalendarStore.ReceiptSchema;
        command.ExecuteNonQuery();

        var localTables = WidgetTables(command, "main");
        var incomingTables = WidgetTables(command, "incoming");
        if (incomingTables.Any(pair => !localTables.ContainsKey(pair.Key)) || localTables.Any(pair =>
            !IsProductTable(pair.Key) && incomingTables.GetValueOrDefault(pair.Key) != pair.Value))
            throw new InvalidDataException("轻办公数据库的扩展表不同，已保留两端数据。");
        foreach (string table in localTables.Keys)
        {
            string name = QuoteIdentifier(table);
            command.CommandText = $"DELETE FROM main.{name}";
            command.ExecuteNonQuery();
            if (!incomingTables.ContainsKey(table))
                continue;
            command.CommandText = "SELECT name FROM pragma_table_info($table, 'incoming') ORDER BY cid";
            command.Parameters.AddWithValue("$table", table);
            List<string> columns = ["rowid"];
            using (var rows = command.ExecuteReader())
                while (rows.Read()) columns.Add(QuoteIdentifier(rows.GetString(0)));
            command.Parameters.Clear();
            string fields = string.Join(',', columns);
            command.CommandText = $"INSERT INTO main.{name} ({fields}) SELECT {fields} FROM incoming.{name}";
            command.ExecuteNonQuery();
        }

        InstallPictures(directory);
        if (previous.Content is not null)
        {
            string recovery = Directory.CreateDirectory(Path.Combine(directory, "widget-sync-recovery")).FullName;
            string backup = Path.Combine(recovery, $"{version:N}.db");
            if (!File.Exists(backup))
                File.Move(previous.DatabasePath, backup);
        }
    }

    public void InstallPictures(string directory)
    {
        foreach (var picture in Files.Skip(1))
        {
            string destination = Path.Combine(directory, picture.Name);
            if (File.Exists(destination) && Hash(destination) != picture.Sha256)
                throw new IOException("本机已有同名但内容不同的便签图片，两端数据均已保留。");
        }
        foreach (var picture in Files.Skip(1))
        {
            string destination = Path.Combine(directory, picture.Name);
            if (!File.Exists(destination))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Move(EntryPath(picture.Name), destination);
            }
        }
    }

    private static bool IsProductTable(string name) => name is "notes" or "todos" or "todo_lists" or
        "todo_dialog_reminders" or "todo_repeat_links" or "todo_monthly_anchors" or
        "calendar_events" or "todo_reminder_receipts" or "calendar_reminder_receipts";

    private static Dictionary<string, string> WidgetTables(SqliteCommand command, string schema)
    {
        command.CommandText = $"SELECT name, type, sql FROM {schema}.sqlite_schema WHERE name NOT GLOB 'sqlite_*'";
        using var rows = command.ExecuteReader();
        Dictionary<string, string> tables = new(StringComparer.Ordinal);
        while (rows.Read())
        {
            string table = rows.GetString(0);
            if (rows.GetString(1) != "table" || !rows.GetString(2).StartsWith("CREATE TABLE ", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("轻办公数据库含有未知的结构，已保留两端数据。");
            tables.Add(table, rows.GetString(2));
        }
        return tables;
    }

    private static string QuoteIdentifier(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";

    private bool ReadContents(out string[] images, out string content)
    {
        using var db = Connect(DatabasePath, SqliteOpenMode.ReadOnly);
        using var query = db.CreateCommand();
        List<string> tables = [];
        query.CommandText = "SELECT name FROM sqlite_schema WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        using (var rows = query.ExecuteReader())
            while (rows.Read()) tables.Add(rows.GetString(0));

        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        bool hasContent = false;
        foreach (string table in tables)
        {
            query.CommandText = "SELECT * FROM \"" + table.Replace("\"", "\"\"") + "\"";
            using var rows = query.ExecuteReader();
            bool started = false;
            while (rows.Read())
            {
                if (!started)
                {
                    AddText(digest, "table:" + table);
                    for (int column = 0; column < rows.FieldCount; column++)
                        AddText(digest, "column:" + rows.GetName(column));
                    started = hasContent = true;
                }
                AddText(digest, "row");
                for (int column = 0; column < rows.FieldCount; column++)
                {
                    string field = rows.GetValue(column) switch
                    {
                        DBNull => "null",
                        string text => "text:" + text,
                        long integer => "integer:" + integer.ToString(CultureInfo.InvariantCulture),
                        double real => "real:" + real.ToString("R", CultureInfo.InvariantCulture),
                        byte[] data => "blob:" + Convert.ToHexString(SHA256.HashData(data)),
                        _ => throw new InvalidDataException("轻办公数据库含未知值类型。")
                    };
                    AddText(digest, field);
                }
            }
        }

        SortedSet<string> files = new(StringComparer.Ordinal);
        if (tables.Contains("notes"))
        {
            query.CommandText = "SELECT image_paths FROM notes WHERE image_paths IS NOT NULL AND image_paths <> ''";
            using var rows = query.ExecuteReader();
            while (rows.Read())
                foreach (string image in JsonSerializer.Deserialize(rows.GetString(0), WidgetSyncJson.Default.StringArray) ?? [])
                {
                    string normalized = image.Replace('\\', '/');
                    if (!IsImage(normalized))
                        throw new InvalidDataException("数据库中存在无法识别的便签图片路径。");
                    files.Add(normalized);
                }
        }
        images = [.. files];
        content = Convert.ToHexString(digest.GetHashAndReset());
        return hasContent;
    }

    private static bool IsImage(string? name) => name is not null && name.StartsWith("images/", StringComparison.Ordinal) &&
        Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _) && name == "images/" + Path.GetFileName(name) &&
        Path.GetExtension(name) is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".webp";

    private static string ContentHash(string data, SnapshotFile[] files)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AddText(digest, data);
        foreach (var file in files.Skip(1))
        {
            AddText(digest, file.Name);
            AddText(digest, file.Sha256);
        }
        return Convert.ToHexString(digest.GetHashAndReset());
    }

    private static void AddText(IncrementalHash digest, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        digest.AppendData(BitConverter.GetBytes(bytes.Length));
        digest.AppendData(bytes);
    }

    internal static SqliteConnection Connect(string path, SqliteOpenMode mode, int timeout = 3)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = timeout
        }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private string EntryPath(string entry) => Path.Combine(scratch, entry);
    private static string Hash(string path)
    {
        using var content = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(content));
    }

    public void Dispose() => Directory.Delete(scratch, true);
}
