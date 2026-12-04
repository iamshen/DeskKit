using System.Text.Json.Nodes;
using DeskKit.Core.Settings;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal static class FileSearchRoots
{
    internal static string[] Read(string dataDirectory)
    {
        var document = SettingsDocument.Read(dataDirectory);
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
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify),
            SearchPathActions.DownloadsFolder()
        ];
        return defaults.Where(IsLocalPath).Select(root => NormalizeRoot(root!)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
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
