using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.Host.Desktop;

public static partial class ConflictDetector
{
    private const uint ProcessSnapshot = 0x02;
    private const int NoMoreFiles = 18;

    private static readonly string[] CandidateNames =
    [
        "WPS", "KSOLAUNCH", "KDESKTOPSERVICE", "DESKTOPMGR", "DESKTOPMGR64",
        "COODESKER", "COODESKER-X64", "FENCES"
    ];

    private static unsafe bool ScanProcessSnapshot(uint shellProcessId, SortedSet<string> conflicts)
    {
        if (!ProcessIdToSessionId((uint)Environment.ProcessId, out uint session))
            return false;

        using var snapshot = CreateToolhelp32Snapshot(ProcessSnapshot, 0);
        ProcessEntry entry = new() { Size = (uint)sizeof(ProcessEntry) };
        if (snapshot.IsInvalid || !Process32FirstW(snapshot, &entry))
            return false;

        do
        {
            bool isShell = shellProcessId != 0 && entry.ProcessId == shellProcessId;
            if (!isShell && !IsSnapshotCandidate(entry.Name))
                continue;
            if (!ProcessIdToSessionId(entry.ProcessId, out uint candidateSession))
                return false;
            if (candidateSession == session)
                ConfirmSnapshotCandidate(entry.ProcessId, isShell, conflicts);
        } while (Process32NextW(snapshot, &entry));

        return Marshal.GetLastPInvokeError() == NoMoreFiles;
    }

    private static unsafe bool IsSnapshotCandidate(char* executable)
    {
        var name = new ReadOnlySpan<char>(executable, 260);
        int end = name.IndexOf('\0');
        if (end <= 0)
            return false;

        return IsCandidate(Path.GetFileNameWithoutExtension(name[..end]));
    }

    private static void ConfirmSnapshotCandidate(uint processId, bool isShell, SortedSet<string> conflicts)
    {
        try
        {
            if (isShell && FindFencesModule((int)processId) is bool shellHasFences)
            {
                if (shellHasFences)
                    conflicts.Add(Fences);
                return;
            }

            using var process = Process.GetProcessById((int)processId);
            if (isShell)
            {
                if (MatchExplorerModules(process) is { } shellConflict)
                    conflicts.Add(shellConflict);
                return;
            }
            string name = process.ProcessName.ToUpperInvariant();
            if (IsCandidate(name) && Match(process, name, false) is { } conflict)
                conflicts.Add(conflict);
        }
        catch (Exception exception) when (exception is ArgumentException or Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // A candidate can exit or become inaccessible after the snapshot.
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct ProcessEntry
    {
        internal uint Size, Usage, ProcessId;
        internal nuint Heap;
        internal uint Module, Threads, Parent;
        internal int Priority;
        internal uint Flags;
        internal fixed char Name[260];
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool Process32FirstW(SafeFileHandle snapshot, ProcessEntry* entry);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool Process32NextW(SafeFileHandle snapshot, ProcessEntry* entry);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ProcessIdToSessionId(uint processId, out uint sessionId);
}
