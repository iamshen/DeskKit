using DeskKit.Core.Storage;
using System.Text.Json.Nodes;
using DeskKit.Core.Settings;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal static class FileSearchRoots
{
    internal static bool PreferEverything(string dataDirectory, bool preview)
    {
        try { return PreferEverything(SettingsDocument.Read(dataDirectory), preview); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }

    internal static bool PreferEverything(JsonObject document, bool preview) =>
        document["search"] is JsonObject group && group["prefer_everything"] is JsonValue value &&
        value.TryGetValue<bool>(out bool enabled) ? enabled : !preview;

    internal static string[] Read(string dataDirectory) => FromDocument(SettingsDocument.Read(dataDirectory));

    internal static string[] FromDocument(JsonObject document)
    {
        if (document.TryGetPropertyValue("search", out var group))
        {
            if (group is not JsonObject search)
                throw new InvalidDataException("search 设置需要 JSON 对象。");
            if (search.TryGetPropertyValue("index_roots", out var configured))
            {
                if (configured is not JsonArray array)
                    throw new InvalidDataException("search.index_roots 必须是本机绝对路径数组。");
                return array.Select(ReadRoot).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        string?[] defaults =
        [
            WindowsKnownFolder.Get(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify),
            WindowsKnownFolder.Get(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify),
            SearchPathActions.DownloadsFolder()
        ];
        return defaults.Where(IsLocalPath).Select(root => NormalizeRoot(root!)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static string[] ParseLines(string text)
    {
        string[] lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Any(line => !IsLocalPath(line)))
            throw new InvalidDataException("每行请输入一个本机绝对目录路径。");
        return lines.Select(NormalizeRoot).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static void Save(string dataDirectory, string[]? roots, bool? preferEverything)
    {
        SettingsDocument.Update(dataDirectory, document =>
        {
            if (document["search"] is null) document["search"] = new JsonObject();
            if (document["search"] is not JsonObject search)
                throw new InvalidDataException("search 设置需要 JSON 对象。");
            if (roots is not null)
            {
                var array = new JsonArray();
                foreach (string root in roots) array.Add((JsonNode)JsonValue.Create(root)!);
                search["index_roots"] = array;
            }
            if (preferEverything is bool enabled)
                search["prefer_everything"] = enabled;
        });
    }

    private static string ReadRoot(JsonNode? item)
    {
        if (item is not JsonValue value || !value.TryGetValue<string>(out string? path) || !IsLocalPath(path))
            throw new InvalidDataException("文件索引范围必须使用本机绝对路径。");
        return NormalizeRoot(path);
    }

    private static bool IsLocalPath(string? path) => path is { Length: >= 3 } && path[1] == ':' && Path.IsPathFullyQualified(path);

    private static string NormalizeRoot(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
