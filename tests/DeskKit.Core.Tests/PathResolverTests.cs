using DeskKit.Core.Storage;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class PathResolverTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("deskkit-paths-");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InitializesProfilePathsWithoutMarkerFile(bool hasSameNamedDirectory)
    {
        if (hasSameNamedDirectory)
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "portable.flag"));
        }

        var roaming = Path.Combine(root.FullName, "roaming");
        var local = Path.Combine(root.FullName, "local");
        var paths = PathResolver.Initialize(root.FullName,
            folder => folder == Environment.SpecialFolder.ApplicationData ? roaming : local);

        Assert.False(paths.IsPortable);
        Assert.Equal(Path.Combine(roaming, "DeskKit"), paths.DataDirectory);
        Assert.Equal(Path.Combine(local, "DeskKit"), paths.CacheDirectory);
        Assert.Empty(Directory.EnumerateFileSystemEntries(paths.DataDirectory));
        Assert.Empty(Directory.EnumerateFileSystemEntries(paths.CacheDirectory));
    }

    [Fact]
    public void InitializesPortablePathsAndPreservesExistingData()
    {
        File.WriteAllText(Path.Combine(root.FullName, "portable.flag"), "");
        var data = Directory.CreateDirectory(Path.Combine(root.FullName, "data"));
        var layout = Path.Combine(data.FullName, "layout.json");
        File.WriteAllText(layout, "{}");
        var paths = PathResolver.Initialize(root.FullName, _ => throw new InvalidOperationException("Portable mode queried a user profile."));

        Assert.True(paths.IsPortable);
        Assert.Equal(data.FullName, paths.DataDirectory);
        Assert.Equal(Path.Combine(root.FullName, "cache"), paths.CacheDirectory);
        Assert.Equal("{}", File.ReadAllText(layout));
        Assert.Equal(layout, Assert.Single(Directory.EnumerateFileSystemEntries(paths.DataDirectory)));
        Assert.Empty(Directory.EnumerateFileSystemEntries(paths.CacheDirectory));
    }

    [Theory]
    [InlineData("data")]
    [InlineData("cache")]
    public void FailsWhenEitherPortableDirectoryCannotBeWritten(string blockedName)
    {
        File.WriteAllText(Path.Combine(root.FullName, "portable.flag"), "");
        var blocked = Path.Combine(root.FullName, blockedName);
        File.WriteAllText(blocked, "original");

        var exception = Assert.Throws<IOException>(() => PathResolver.Initialize(root.FullName, _ => throw new InvalidOperationException("Portable mode queried a user profile.")));

        Assert.Contains(blocked, exception.Message);
        Assert.Equal("original", File.ReadAllText(blocked));
    }

    [Fact]
    public void RejectsMissingProfileRoot()
    {
        var exception = Assert.Throws<IOException>(() => PathResolver.Initialize(root.FullName,
            folder => folder == Environment.SpecialFolder.ApplicationData ? "" : root.FullName));

        Assert.Contains("%APPDATA%", exception.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.FullName));
    }

    public void Dispose() => root.Delete(recursive: true);
}
