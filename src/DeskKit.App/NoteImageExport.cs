using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe class NoteImageExport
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

    public static void Save(nint owner, string original)
    {
        string extension = Path.GetExtension(original).TrimStart('.');
        char[] path = new char[32768];
        ("便签图片." + extension).AsSpan().CopyTo(path);
        fixed (char* file = path, suffix = extension, folder = Path.GetDirectoryName(original), title = "另存原图", filter = $"原始图片 (*.{extension})\0*.{extension}\0\0")
        {
            OpenFileName dialog = new() { Size = (uint)sizeof(OpenFileName), Owner = owner, Title = title, InitialDirectory = folder,
                File = file, MaxFile = (uint)path.Length, Filter = filter, FilterIndex = 1, DefaultExtension = suffix,
                Flags = 0x0208080A }; // DONTADDTORECENT | EXPLORER | PATHMUSTEXIST | NOCHANGEDIR | OVERWRITEPROMPT
            if (!GetSaveFileNameW(ref dialog))
            {
                uint error = CommDlgExtendedError();
                if (error != 0) throw new Win32Exception((int)error);
                return;
            }
            string destination = new(file);
            if (string.Equals(destination, original, StringComparison.OrdinalIgnoreCase)) return;
            string temp = Path.Combine(Path.GetDirectoryName(destination)!, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.Copy(original, temp);
                File.Move(temp, destination, overwrite: true);
            }
            finally { File.Delete(temp); }
        }
    }

    [DllImport("comdlg32", ExactSpelling = true)] private static extern bool GetSaveFileNameW(ref OpenFileName dialog);
    [DllImport("comdlg32")] private static extern uint CommDlgExtendedError();
}
