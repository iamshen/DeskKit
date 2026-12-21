using System.Runtime.InteropServices;
using DeskKit.Core.Interop;

namespace DeskKit.Core.Storage;

public static class WindowsKnownFolder
{
    public static string Get(Environment.SpecialFolder folder,
        Environment.SpecialFolderOption option = Environment.SpecialFolderOption.None)
    {
        if (!OperatingSystem.IsWindows())
            return Environment.GetFolderPath(folder, option);

        var (id, fallback) = folder switch
        {
            Environment.SpecialFolder.ApplicationData => ("3EB685DB-65F9-4CF6-A03A-E3EF65729F3D", "APPDATA"),
            Environment.SpecialFolder.LocalApplicationData => ("F1B32785-6FBA-4FCF-9D55-7B8E7F157091", "LOCALAPPDATA"),
            Environment.SpecialFolder.DesktopDirectory => ("B4BFCC3A-DB2C-424C-B029-7FE99A87C641", null),
            Environment.SpecialFolder.CommonDesktopDirectory => ("C4AA340D-F20F-4863-AFEF-F87EF2E6BA25", null),
            Environment.SpecialFolder.MyDocuments => ("FDD39AD0-238F-46AF-ADB4-6C85480369C7", null),
            Environment.SpecialFolder.Recent => ("AE50C081-EBD2-438A-8655-8A092E34987A", null),
            Environment.SpecialFolder.Programs => ("A77F5D77-2E2B-44C3-A6A2-ABA601054A51", null),
            Environment.SpecialFolder.CommonPrograms => ("0139D44E-6AFE-49F2-8690-3DAFCAE6FFB8", null),
            _ => ((string?)null, (string?)null)
        };
        if (id is null || !Enum.IsDefined(option))
            return Environment.GetFolderPath(folder, option);

        return Get(new Guid(id), option) ??
            (fallback is null ? string.Empty : Environment.GetEnvironmentVariable(fallback) ?? string.Empty);
    }

    public static string? Get(Guid id, Environment.SpecialFolderOption option)
    {
        nint shell = SystemShell.Load();
        if (shell == 0)
            return null;
        try
        {
            if (!NativeLibrary.TryGetExport(shell, "SHGetKnownFolderPath", out nint export))
                return null;
            var query = Marshal.GetDelegateForFunctionPointer<QueryKnownFolder>(export);
            int status = query(in id, (uint)option, 0, out nint path);
            try { return status == 0 ? Marshal.PtrToStringUni(path) : null; }
            finally { Marshal.FreeCoTaskMem(path); }
        }
        finally { SystemShell.Free(shell); }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int QueryKnownFolder(in Guid id, uint flags, nint token, out nint path);
}
