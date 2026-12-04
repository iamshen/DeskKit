using System.Text.Json;
using System.Text.Json.Serialization;
using DeskKit.Search;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal sealed record RecentDocument(string Path, long UnixMilliseconds);

internal static class RecentDocumentHistory
{
    private const int Limit = 80;
    private const string CacheName = "recent-search.json";
    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".csv", ".doc", ".docm", ".docx", ".dps", ".et", ".md", ".odp", ".ods", ".odt", ".pdf", ".ppt", ".pptx",
        ".rtf", ".txt", ".wps", ".xls", ".xlsm", ".xlsx"
    };

    internal static IEnumerable<SearchDocument> Search(string cacheDirectory, string systemDirectory, CancellationToken token)
    {
        var fromWindows = RecentShortcuts.Read(systemDirectory, token)
            .Select(shortcut => new RecentDocument(shortcut.TargetPath, shortcut.UnixMilliseconds));
        return Read(cacheDirectory).Concat(fromWindows)
            .Where(item => item is not null && IsDocument(item.Path))
            .OrderByDescending(item => item.UnixMilliseconds)
            .DistinctBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .Take(Limit)
            .Select(item => new SearchDocument(SearchCategory.Recent, item.Path, Path.GetFileName(item.Path), string.Empty));
    }

    internal static void Record(string cacheDirectory, string path)
    {
        if (!IsDocument(path))
            return;
        try
        {
            Directory.CreateDirectory(cacheDirectory);
            var current = new RecentDocument(path, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            RecentDocument[] documents = Read(cacheDirectory).Where(item => item is not null).Prepend(current)
                .DistinctBy(item => item.Path, StringComparer.OrdinalIgnoreCase).Take(Limit).ToArray();
            string destination = Path.Combine(cacheDirectory, CacheName);
            string temporary = destination + $".{Guid.NewGuid():N}.tmp";
            try
            {
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    JsonSerializer.Serialize(output, documents, RecentDocumentJson.Default.RecentDocumentArray);
                File.Move(temporary, destination, true);
            }
            finally { File.Delete(temporary); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private static RecentDocument[] Read(string cacheDirectory)
    {
        try
        {
            using var input = new FileStream(Path.Combine(cacheDirectory, CacheName), FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            return JsonSerializer.Deserialize(input, RecentDocumentJson.Default.RecentDocumentArray) ?? [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    private static bool IsDocument(string? path) => path is { Length: >= 3 } && path[1] == ':' &&
        Path.IsPathFullyQualified(path) && DocumentExtensions.Contains(Path.GetExtension(path)) && File.Exists(path);
}

[JsonSerializable(typeof(RecentDocument[]))]
internal sealed partial class RecentDocumentJson : JsonSerializerContext;
