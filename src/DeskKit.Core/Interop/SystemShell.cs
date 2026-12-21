using System.Runtime.InteropServices;

namespace DeskKit.Core.Interop;

public static class SystemShell
{
    // Each caller owns exactly this loader reference and releases it after the call.
    public static nint Load() => LoadLibraryExW("shell32.dll", 0, 0x00000800); // LOAD_LIBRARY_SEARCH_SYSTEM32

    public static void Free(nint library) => FreeLibrary(library);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint LoadLibraryExW(string name, nint file, uint flags);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FreeLibrary(nint library);
}
