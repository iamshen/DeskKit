using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("DeskKit.Core.Tests")]

namespace DeskKit.Core.Storage;

public sealed record StoragePaths(string DataDirectory, string CacheDirectory, bool IsPortable);

public static class PathResolver
{
    public static StoragePaths Initialize() => Initialize(
        AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify));

    internal static StoragePaths Initialize(string executableDirectory, string roamingProfile, string localProfile)
    {
        var marker = Path.Combine(executableDirectory, "portable.flag");
        var paths = HasPortableMarker(marker)
            ? new StoragePaths(Path.Combine(executableDirectory, "data"), Path.Combine(executableDirectory, "cache"), IsPortable: true)
            : new StoragePaths(GetProfileDirectory(roamingProfile, "APPDATA"), GetProfileDirectory(localProfile, "LOCALAPPDATA"), IsPortable: false);

        EnsureWritable(paths.DataDirectory);
        EnsureWritable(paths.CacheDirectory);
        return paths;
    }

    private static bool HasPortableMarker(string marker)
    {
        try
        {
            return (File.GetAttributes(marker) & FileAttributes.Directory) == 0;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    private static string GetProfileDirectory(string profile, string name)
    {
        if (!Path.IsPathFullyQualified(profile))
        {
            throw new IOException($"Windows 未提供有效的 %{name}% 目录。");
        }

        return Path.Combine(profile, "DeskKit");
    }

    private static void EnsureWritable(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, Path.GetRandomFileName());
            using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            stream.WriteByte(0);
            stream.Flush();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"无法写入 DeskKit 存储目录“{directory}”。{exception.Message}", exception);
        }
    }
}
