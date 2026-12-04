namespace DeskKit.Core.Desktop;

public sealed record DirectoryEntry(string Name, string FullPath, FileAttributes Attributes)
{
    public long Length { get; init; }
    public DateTime LastWriteTimeUtc { get; init; }
    public bool IsDirectory => (Attributes & FileAttributes.Directory) != 0;
}
