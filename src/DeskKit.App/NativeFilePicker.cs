using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe class NativeFilePicker
{
    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileName
    {
        public uint Size;
        public nint Owner, Instance;
        public char* Filter;
        public nint CustomFilter;
        public uint MaxCustomFilter, FilterIndex;
        public char* File;
        public uint MaxFile;
        public nint FileTitle;
        public uint MaxFileTitle;
        public char* InitialDirectory;
        public char* Title;
        public uint Flags;
        public ushort FileOffset, ExtensionOffset;
        public char* DefaultExtension;
        public nint CustomData, Hook, Template, Reserved;
        public uint ReservedFlags, FlagsEx;
    }

    public static string? Choose(nint owner, string? directory, string basename, string extension, string caption, string type, bool save = true)
    {
        char[] path = new char[32768];
        if (basename.Length != 0)
            (basename + "." + extension).AsSpan().CopyTo(path);
        fixed (char* file = path, suffix = extension, folder = directory, title = caption, filter = $"{type} (*.{extension})\0*.{extension}\0\0")
        {
            OpenFileName dialog = new() { Size = (uint)sizeof(OpenFileName), Owner = owner, Title = title, InitialDirectory = folder,
                File = file, MaxFile = (uint)path.Length, Filter = filter, FilterIndex = 1, DefaultExtension = suffix,
                Flags = 0x02080808 | (save ? 0x2u : 0x1000u) }; // DONTADDTORECENT | EXPLORER | PATHMUSTEXIST | NOCHANGEDIR | OVERWRITEPROMPT or FILEMUSTEXIST
            if (!(save ? GetSaveFileNameW(ref dialog) : GetOpenFileNameW(ref dialog)))
            {
                uint error = CommDlgExtendedError();
                if (error != 0) throw new Win32Exception((int)error);
                return null;
            }
            return new string(file);
        }
    }

    [DllImport("comdlg32", ExactSpelling = true)] private static extern bool GetOpenFileNameW(ref OpenFileName dialog);
    [DllImport("comdlg32", ExactSpelling = true)] private static extern bool GetSaveFileNameW(ref OpenFileName dialog);
    [DllImport("comdlg32")] private static extern uint CommDlgExtendedError();
}
