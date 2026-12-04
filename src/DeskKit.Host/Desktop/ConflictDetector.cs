using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.Host.Desktop;

public static partial class ConflictDetector
{
    private const string Wps = "WPS 桌面助手";
    private const string Tencent = "腾讯桌面整理";
    private const string Coodesker = "酷呆桌面";
    private const string Fences = "Stardock Fences";
    private const uint QueryLimitedInformation = 0x1000;
    // Windows WDK PROCESSINFOCLASS value for querying a command line.
    private const int ProcessCommandLineInformation = 60;

    public static string[] Detect()
    {
        nint shellWindow = GetShellWindow();
        uint shellProcessId = 0;
        if (shellWindow != 0)
        {
            GetWindowThreadProcessId(shellWindow, out shellProcessId);
        }

        var conflicts = new SortedSet<string>(StringComparer.Ordinal);
        if (!ScanProcessSnapshot(shellProcessId, conflicts))
        {
            conflicts.Clear();
            ScanManagedProcesses(shellProcessId, conflicts);
        }
        return [.. conflicts];
    }

    private static void ScanManagedProcesses(uint shellProcessId, SortedSet<string> conflicts)
    {
        using var current = Process.GetCurrentProcess();
        int sessionId = current.SessionId;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    string name = process.ProcessName.ToUpperInvariant();
                    bool isShell = process.Id == shellProcessId;
                    if ((isShell || IsCandidate(name)) && process.SessionId == sessionId)
                    {
                        string? conflict = Match(process, name, isShell);
                        if (conflict is not null)
                        {
                            conflicts.Add(conflict);
                        }
                    }
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    // A candidate can exit or become inaccessible after the snapshot.
                }
            }
        }
    }

    private static bool IsCandidate(ReadOnlySpan<char> name)
    {
        foreach (string candidate in CandidateNames)
        {
            if (name.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string? Match(Process process, string name, bool isShell)
    {
        if (isShell)
        {
            if (FindFencesModule(process.Id) is bool found)
                return found ? Fences : null;
            return MatchExplorerModules(process);
        }

        if (name is "WPS" or "KSOLAUNCH" && !HasDesktopArgument(process.Id))
        {
            return null;
        }

        FileVersionInfo? version = process.MainModule?.FileVersionInfo;
        if (version is null)
        {
            return null;
        }

        if (name is "WPS" or "KSOLAUNCH" or "KDESKTOPSERVICE")
        {
            string? company = version.CompanyName;
            return company is not null
                && (company.Contains("Kingsoft", StringComparison.OrdinalIgnoreCase) || company.Contains("金山办公", StringComparison.Ordinal))
                ? Wps : null;
        }

        if (name is "DESKTOPMGR" or "DESKTOPMGR64")
        {
            return string.Equals(version.CompanyName, "Tencent", StringComparison.OrdinalIgnoreCase)
                && version.ProductName == "桌面整理" ? Tencent : null;
        }

        if (name is "COODESKER" or "COODESKER-X64")
        {
            return string.Equals(version.ProductName, "Coodesker", StringComparison.OrdinalIgnoreCase) ? Coodesker : null;
        }

        return IsStardock(version) ? Fences : null;
    }

    private static string? MatchExplorerModules(Process process)
    {
        foreach (ProcessModule module in process.Modules)
        {
            if (module.ModuleName.ToUpperInvariant() is "DESKTOPDOCK.DLL" or "DESKTOPDOCK64.DLL"
                && IsStardock(module.FileVersionInfo))
            {
                return Fences;
            }
        }
        return null;
    }

    private static bool IsStardock(FileVersionInfo version)
    {
        return version.CompanyName is "Stardock" or "Stardock Corporation" or "Stardock Systems";
    }

    private static unsafe bool HasDesktopArgument(int processId)
    {
        using SafeProcessHandle process = OpenProcess(QueryLimitedInformation, false, processId);
        if (process.IsInvalid)
        {
            return false;
        }

        NtQueryInformationProcess(process, ProcessCommandLineInformation, null, 0, out uint required);
        // UNICODE_STRING uses a 16-bit byte length. Leave room for the structure and terminator.
        if (required < sizeof(CommandLine) || required > ushort.MaxValue + sizeof(CommandLine) + sizeof(char))
        {
            return false;
        }

        var storage = new byte[required];
        fixed (byte* buffer = storage)
        {
            int result = NtQueryInformationProcess(process, ProcessCommandLineInformation, buffer, required, out _);
            if (result < 0)
            {
                return false;
            }

            var commandLine = (CommandLine*)buffer;
            byte* text = (byte*)commandLine->Buffer;
            int length = commandLine->Length;
            if (length % sizeof(char) != 0 || text < buffer + sizeof(CommandLine) || text > buffer + required
                || length > buffer + required - text)
            {
                return false;
            }

            string value = new(commandLine->Buffer, 0, length / sizeof(char));
            nint arguments = CommandLineToArgvW(value, out int count);
            if (arguments == 0)
            {
                return false;
            }

            try
            {
                var argv = (char**)arguments;
                for (int i = 1; i < count; i++)
                {
                    if (string.Equals(new string(argv[i]), "/kdesktop", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            finally
            {
                LocalFree(arguments);
            }
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct CommandLine
    {
        public ushort Length;
        public ushort MaximumLength;
        public char* Buffer;
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetShellWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("kernel32.dll")]
    private static partial SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [LibraryImport("ntdll.dll")]
    private static unsafe partial int NtQueryInformationProcess(SafeProcessHandle process, int informationClass, byte* information, uint length, out uint returnLength);

    [LibraryImport("shell32.dll", EntryPoint = "CommandLineToArgvW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CommandLineToArgvW(string commandLine, out int count);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint address);
}
