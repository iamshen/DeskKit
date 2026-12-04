using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DeskKit.Shell.Desktop;

public static partial class SearchPathActions
{
    public static void Open(string path)
    {
        CheckExists(path);
        using var started = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    public static void Reveal(string path)
    {
        CheckExists(path);
        Marshal.ThrowExceptionForHR(CoInitializeEx(0, 6)); // STA without OLE1 DDE.
        try
        {
            Marshal.ThrowExceptionForHR(SHParseDisplayName(path, 0, out nint item, 0, 0));
            try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, 0, 0)); }
            finally { Marshal.FreeCoTaskMem(item); }
        }
        finally { CoUninitialize(); }
    }

    public static void CopyPath(nint owner, string path)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("无法复制无效路径。", nameof(path));
        nint memory = GlobalAlloc(0x42, checked((nuint)(path.Length + 1) * 2)); // GMEM_MOVEABLE | GMEM_ZEROINIT
        if (memory == 0)
            throw new Win32Exception();
        try
        {
            nint text = GlobalLock(memory);
            if (text == 0)
                throw new Win32Exception();
            try { Marshal.Copy(path.ToCharArray(), 0, text, path.Length); }
            finally { GlobalUnlock(memory); }
            if (!OpenClipboard(owner))
                throw new Win32Exception();
            try
            {
                if (!EmptyClipboard() || SetClipboardData(13, memory) == 0) // CF_UNICODETEXT
                    throw new Win32Exception();
                memory = 0; // Clipboard now owns the memory.
            }
            finally { CloseClipboard(); }
        }
        finally
        {
            if (memory != 0)
                GlobalFree(memory);
        }
    }

    public static string? DownloadsFolder()
    {
        Guid downloads = new("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(in downloads, 0x4000, 0, out var path) < 0) // KF_FLAG_DONT_VERIFY
            return null;
        try { return Marshal.PtrToStringUni(path); }
        finally { Marshal.FreeCoTaskMem(path); }
    }

    private static void CheckExists(string path)
    {
        if (!Path.IsPathFullyQualified(path) || (!File.Exists(path) && !Directory.Exists(path)))
            throw new FileNotFoundException("该文件或文件夹已不可用。", path);
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string displayName, nint binding, out nint item, uint mask, nint attributes);
    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(nint folder, uint count, nint items, uint flags);
    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, out nint path);
    [LibraryImport("ole32.dll")] private static partial int CoInitializeEx(nint reserved, uint flags);
    [LibraryImport("ole32.dll")] private static partial void CoUninitialize();
    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial nint GlobalAlloc(uint flags, nuint bytes);
    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial nint GlobalLock(nint memory);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(nint memory);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalFree(nint memory);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(nint owner);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EmptyClipboard();
    [LibraryImport("user32.dll", SetLastError = true)] private static partial nint SetClipboardData(uint format, nint memory);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
}
