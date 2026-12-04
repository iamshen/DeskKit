using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.Host.Desktop;

public static partial class ConflictDetector
{
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ModuleEntry
    {
        internal uint Size, ModuleId, ProcessId, GlobalUsage, ProcessUsage;
        internal nint BaseAddress;
        internal uint BaseSize;
        internal nint Module;
        internal fixed char Name[256];
        internal fixed char Path[260];
    }

    private static unsafe bool? FindFencesModule(int processId)
    {
        using SafeFileHandle snapshot = CreateToolhelp32Snapshot(0x08 | 0x10, (uint)processId);
        if (snapshot.IsInvalid) return null;
        ModuleEntry entry = new() { Size = (uint)sizeof(ModuleEntry) };
        if (!Module32FirstW(snapshot, &entry)) return null;
        do
        {
            var name = new ReadOnlySpan<char>(entry.Name, 256);
            int end = name.IndexOf('\0');
            if (end < 0) return null;
            name = name[..end];
            if (name.Equals("DesktopDock.dll", StringComparison.OrdinalIgnoreCase) ||
                 name.Equals("DesktopDock64.dll", StringComparison.OrdinalIgnoreCase))
            {
                int length = new ReadOnlySpan<char>(entry.Path, 260).IndexOf('\0');
                if (length is <= 0 or >= 259) return null;
                if (IsStardock(FileVersionInfo.GetVersionInfo(new string(entry.Path, 0, length))))
                    return true;
            }
        } while (Module32NextW(snapshot, &entry));
        return Marshal.GetLastPInvokeError() == 18 ? false : null; // ERROR_NO_MORE_FILES
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool Module32FirstW(SafeFileHandle snapshot, ModuleEntry* entry);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool Module32NextW(SafeFileHandle snapshot, ModuleEntry* entry);
}
