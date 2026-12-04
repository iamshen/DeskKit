using System.Runtime.InteropServices;

namespace DeskKit.Shell.Desktop;

public readonly record struct RecentShortcut(string TargetPath, long UnixMilliseconds);

public static unsafe partial class RecentShortcuts
{
    private static readonly Guid ShellLink = new("00021401-0000-0000-C000-000000000046");
    private static readonly Guid ShellLinkW = new("000214F9-0000-0000-C000-000000000046");
    private static readonly Guid PersistFile = new("0000010B-0000-0000-C000-000000000046");

    public static IReadOnlyList<RecentShortcut> Read(string directory, CancellationToken token)
    {
        if (!Directory.Exists(directory) || CoInitializeEx(0, 0) < 0)
            return [];
        try
        {
            if (CoCreateInstance(in ShellLink, 0, 1, in ShellLinkW, out nint link) < 0)
                return [];
            try
            {
                Guid persistId = PersistFile;
                nint persist;
                var query = (delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(nint**)link)[0];
                if (query(link, &persistId, &persist) < 0)
                    return [];
                try { return ReadLinks(directory, link, persist, token); }
                finally { Release(persist); }
            }
            finally { Release(link); }
        }
        finally { CoUninitialize(); }
    }

    private static IReadOnlyList<RecentShortcut> ReadLinks(string directory, nint link, nint persist, CancellationToken token)
    {
        List<RecentShortcut> documents = [];
        // IUnknown (0–2), IPersist.GetClassID (3), IPersistFile.IsDirty (4), IPersistFile.Load (5).
        var load = (delegate* unmanaged[Stdcall]<nint, char*, uint, int>)(*(nint**)persist)[5];
        // IShellLinkW.GetPath is the first method after IUnknown.
        var getPath = (delegate* unmanaged[Stdcall]<nint, char*, int, nint, uint, int>)(*(nint**)link)[3];
        Span<char> buffer = stackalloc char[260];
        try
        {
            var recent = new DirectoryInfo(directory).EnumerateFiles("*.lnk", new EnumerationOptions
            {
                IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
            }).OrderByDescending(entry => entry.LastWriteTimeUtc).Take(128);
            foreach (var shortcut in recent)
            {
                token.ThrowIfCancellationRequested();
                fixed (char* name = shortcut.FullName)
                fixed (char* path = buffer)
                {
                    buffer.Clear();
                    if (load(persist, name, 0x20) != 0 || getPath(link, path, buffer.Length, 0, 4) != 0)
                        continue;
                    int end = buffer.IndexOf('\0');
                    if (end > 0)
                        documents.Add(new(Environment.ExpandEnvironmentVariables(new string(buffer[..end])),
                            new DateTimeOffset(shortcut.LastWriteTimeUtc).ToUnixTimeMilliseconds()));
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return documents;
    }

    private static void Release(nint value) => ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)value)[2])(value);

    [LibraryImport("ole32.dll")] private static partial int CoInitializeEx(nint reserved, uint flags);
    [LibraryImport("ole32.dll")] private static partial void CoUninitialize();
    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid type, nint outer, uint context, in Guid contract, out nint value);
}
