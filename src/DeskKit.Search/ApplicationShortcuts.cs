namespace DeskKit.Search;

public static class ApplicationShortcuts
{
    public static IEnumerable<SearchDocument> Read(IEnumerable<string> programsDirectories, CancellationToken token)
    {
        List<SearchDocument> documents = [];
        var relativeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
        };
        foreach (string root in programsDirectories)
        {
            if (!Directory.Exists(root))
                continue;
            try
            {
                foreach (string shortcut in Directory.EnumerateFiles(root, "*", options))
                {
                    token.ThrowIfCancellationRequested();
                    string extension = Path.GetExtension(shortcut);
                    if (!extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) &&
                        !extension.Equals(".appref-ms", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (relativeNames.Add(Path.GetRelativePath(root, shortcut)))
                        documents.Add(new(SearchCategory.Applications, shortcut, Path.GetFileNameWithoutExtension(shortcut), string.Empty));
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return documents;
    }
}
