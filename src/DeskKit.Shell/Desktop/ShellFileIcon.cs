using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.Shell.Desktop;

public sealed class ShellFileIcon : SafeHandleZeroOrMinusOneIsInvalid
{
    private ShellFileIcon(nint ownedIcon) : base(ownsHandle: true) => SetHandle(ownedIcon);

    public static ShellFileIcon? Load(string path)
    {
        const uint iconWithOverlays = 0x100 | 0x20; // SHGFI_ICON | SHGFI_ADDOVERLAYS
        if (SHGetFileInfoW(path, 0, out var info, (uint)Marshal.SizeOf<ShellFileInfo>(), iconWithOverlays) == 0 || info.Icon == 0)
            return null;
        return new(info.Icon);
    }

    protected override bool ReleaseHandle() => DestroyIcon(handle);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public nint Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [DllImport("shell32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nuint SHGetFileInfoW(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);

    [DllImport("user32", ExactSpelling = true)]
    private static extern bool DestroyIcon(nint icon);
}
