namespace DeskKit.Core.Desktop;

public enum DirectorySourceKind
{
    UserDesktop,
    PublicDesktop,
    Mapped
}

public sealed record DirectorySource(DirectorySourceKind Kind, string Path);
