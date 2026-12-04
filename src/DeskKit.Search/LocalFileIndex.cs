using System.IO.Enumeration;
using Microsoft.Data.Sqlite;

namespace DeskKit.Search;

public sealed class LocalFileIndex : IDisposable
{
    private const string DatabaseName = "search-files.db";
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS indexed_files(
            rowid INTEGER PRIMARY KEY, file_path TEXT NOT NULL UNIQUE,
            file_name TEXT NOT NULL, extension TEXT NOT NULL, is_directory INTEGER NOT NULL);
        CREATE VIRTUAL TABLE IF NOT EXISTS search_index USING fts5(
            file_name, file_path UNINDEXED, extension, is_directory UNINDEXED, tokenize='trigram case_sensitive 1');
        CREATE TRIGGER IF NOT EXISTS indexed_files_add AFTER INSERT ON indexed_files BEGIN
            INSERT INTO search_index(rowid,file_name,file_path,extension,is_directory)
            VALUES(NEW.rowid,NEW.file_name,NEW.file_path,NEW.extension,NEW.is_directory);
        END;
        CREATE TRIGGER IF NOT EXISTS indexed_files_remove AFTER DELETE ON indexed_files BEGIN
            DELETE FROM search_index WHERE rowid=OLD.rowid;
        END;
        CREATE TRIGGER IF NOT EXISTS indexed_files_change AFTER UPDATE ON indexed_files BEGIN
            UPDATE search_index SET file_name=NEW.file_name,file_path=NEW.file_path,
                extension=NEW.extension,is_directory=NEW.is_directory WHERE rowid=OLD.rowid;
        END;
        """;

    private readonly SqliteConnection database;

    public LocalFileIndex(string cacheDirectory, IReadOnlyList<string> roots, CancellationToken cancellationToken)
        : this(cacheDirectory, DatabaseName, roots, cancellationToken) { }

    private LocalFileIndex(string cacheDirectory, string databaseName, IReadOnlyList<string> roots, CancellationToken cancellationToken)
    {
        string cache = Path.TrimEndingDirectorySeparator(Path.GetFullPath(cacheDirectory));
        Directory.CreateDirectory(cache);
        database = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(cache, databaseName), Pooling = false, DefaultTimeout = 2
        }.ToString());
        try
        {
            database.Open();
            Refresh(cache, roots, cancellationToken);
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }

    public static void Rebuild(string cacheDirectory, IReadOnlyList<string> roots, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string cache = Path.GetFullPath(cacheDirectory);
        string temporaryName = $"{DatabaseName}.{Guid.NewGuid():N}.tmp";
        string temporary = Path.Combine(cache, temporaryName);
        try
        {
            using (new LocalFileIndex(cache, temporaryName, roots, cancellationToken)) { }
            ReplaceCache(temporary, Path.Combine(cache, DatabaseName), cancellationToken);
        }
        finally { File.Delete(temporary); }
    }

    private static void ReplaceCache(string source, string destination, CancellationToken cancellationToken)
    {
        for (int attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception error) when (attempt < 5 && (error is IOException or UnauthorizedAccessException) &&
                (error.HResult & 0xffff) is 5 or 32 or 33)
            {
                // Windows can report access denied when an open handle prevents replacement.
                Thread.Sleep(50);
            }
        }
    }

    private void Refresh(string cache, IReadOnlyList<string> roots, CancellationToken cancellationToken)
    {
        using var transaction = database.BeginTransaction();
        using var command = database.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = Schema + """
            CREATE TEMP TABLE discovered(
                file_path TEXT PRIMARY KEY, file_name TEXT NOT NULL,
                extension TEXT NOT NULL, is_directory INTEGER NOT NULL) WITHOUT ROWID;
            """;
        command.ExecuteNonQuery();
        command.CommandText = "INSERT OR IGNORE INTO discovered VALUES($path,$name,$extension,$directory)";
        var path = command.Parameters.Add("$path", SqliteType.Text);
        var name = command.Parameters.Add("$name", SqliteType.Text);
        var extension = command.Parameters.Add("$extension", SqliteType.Text);
        var directory = command.Parameters.Add("$directory", SqliteType.Integer);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System
        };
        string cachePrefix = Path.EndsInDirectorySeparator(cache) ? cache : cache + Path.DirectorySeparatorChar;
        bool OutsideCache(string candidate) => !candidate.Equals(cache, StringComparison.OrdinalIgnoreCase) &&
            !candidate.StartsWith(cachePrefix, StringComparison.OrdinalIgnoreCase);
        string cacheName = Path.GetFileName(cache);
        bool IncludeEntry(ref FileSystemEntry entry) => !entry.IsDirectory ||
            !entry.FileName.Equals(cacheName, StringComparison.OrdinalIgnoreCase) || OutsideCache(entry.ToFullPath());
        // Match the spelling returned by enumeration. Windows also supports case-sensitive directories.
        var explicitRoots = new HashSet<string>(StringComparer.Ordinal);
        foreach (string configured in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(configured))
                continue;
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(configured));
            if (OutsideCache(root) && (File.GetAttributes(root) & FileAttributes.ReparsePoint) == 0)
                explicitRoots.Add(root);
        }

        var boundaryNames = explicitRoots.Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal)
            .GetAlternateLookup<ReadOnlySpan<char>>();
        bool Recurse(ref FileSystemEntry entry) => IncludeEntry(ref entry) &&
            (!boundaryNames.Contains(entry.FileName) || !explicitRoots.Contains(entry.ToFullPath()));

        foreach (string root in explicitRoots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var files = new FileSystemEnumerable<FileEntry>(root,
                static (ref FileSystemEntry entry) => new(entry.ToFullPath(), entry.FileName.ToString(), entry.IsDirectory), options)
            {
                ShouldRecursePredicate = explicitRoots.Count > 1 ? Recurse : IncludeEntry,
                ShouldIncludePredicate = IncludeEntry
            };
            foreach (var item in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                path.Value = item.Path;
                name.Value = FtsTerm.Normalize(item.Name);
                extension.Value = item.IsDirectory ? string.Empty : FtsTerm.Normalize(Path.GetExtension(item.Name));
                directory.Value = item.IsDirectory;
                command.ExecuteNonQuery();
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        command.Parameters.Clear();
        command.CommandText = """
            INSERT INTO indexed_files(file_path,file_name,extension,is_directory)
            SELECT file_path,file_name,extension,is_directory FROM discovered WHERE true
            ON CONFLICT(file_path) DO UPDATE SET file_name=excluded.file_name,extension=excluded.extension,is_directory=excluded.is_directory
            WHERE indexed_files.file_name!=excluded.file_name OR indexed_files.extension!=excluded.extension
                OR indexed_files.is_directory!=excluded.is_directory;
            DELETE FROM indexed_files WHERE NOT EXISTS(SELECT 1 FROM discovered WHERE file_path=indexed_files.file_path);
            DROP TABLE discovered;
            """;
        command.ExecuteNonQuery();
        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
    }

    public IReadOnlyList<SearchResult> Find(string query)
    {
        if (!FtsTerm.TryCreate(query, out var term))
            return [];
        using var command = database.CreateCommand();
        command.CommandText = term.IsShort
            ? "SELECT file_path FROM indexed_files WHERE instr(file_name,$query)>0 OR instr(extension,$query)>0 ORDER BY file_name,file_path LIMIT $limit"
            : "SELECT file_path FROM search_index WHERE search_index MATCH $query ORDER BY bm25(search_index,5,0,1),file_name,file_path LIMIT $limit";
        command.Parameters.AddWithValue("$query", term.Value);
        command.Parameters.AddWithValue("$limit", QuickSearchIndex.ResultLimit);
        using var rows = command.ExecuteReader();
        List<SearchResult> results = [];
        while (rows.Read())
        {
            string path = rows.GetString(0);
            results.Add(new(SearchCategory.Files, path, Path.GetFileName(path)));
        }
        return results;
    }

    public void Dispose() => database.Dispose();

    private readonly record struct FileEntry(string Path, string Name, bool IsDirectory);
}
