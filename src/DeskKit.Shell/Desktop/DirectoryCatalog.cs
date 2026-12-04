using DeskKit.Core.Desktop;

namespace DeskKit.Shell.Desktop;

public static class DirectoryCatalog
{
    public static DirectorySource[] GetDesktopSources()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        var sources = new List<DirectorySource>(2);
        if (desktop.Length != 0)
        {
            sources.Add(new DirectorySource(DirectorySourceKind.UserDesktop, desktop));
        }
        if (publicDesktop.Length != 0)
        {
            sources.Add(new DirectorySource(DirectorySourceKind.PublicDesktop, publicDesktop));
        }
        return [.. sources];
    }

    public static DirectoryEntry[] Read(DirectorySource source)
    {
        var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
        var directory = new DirectoryInfo(source.Path);
        return directory.EnumerateFileSystemInfos("*", options)
            .Select(entry => new DirectoryEntry(entry.Name, entry.FullName, entry.Attributes)
            {
                Length = entry is FileInfo file ? file.Length : 0,
                LastWriteTimeUtc = entry.LastWriteTimeUtc
            })
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal)
            .ToArray();
    }
}
