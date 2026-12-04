namespace DeskKit.Core.Desktop;

public sealed record DirectoryEntry(string Name, string FullPath, FileAttributes Attributes)
{
    public bool IsDirectory => (Attributes & FileAttributes.Directory) != 0;
}
