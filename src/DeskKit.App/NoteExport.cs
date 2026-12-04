using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe class NoteExport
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

    public static void SaveImage(nint owner, string original)
    {
        string extension = Path.GetExtension(original).TrimStart('.');
        string? destination = Choose(owner, Path.GetDirectoryName(original), "便签图片", extension, "另存原图", "原始图片");
        if (destination is null || string.Equals(destination, original, StringComparison.OrdinalIgnoreCase)) return;
        Write(destination, temp => File.Copy(original, temp));
    }

    public static void SaveMarkdown(nint owner, string directory, string body, IReadOnlyList<string> images)
    {
        string? destination = Choose(owner, directory, "便签", "md", "导出 Markdown", "Markdown 文档");
        if (destination is null) return;
        Write(destination, temp =>
        {
            using var writer = new StreamWriter(temp);
            writer.Write(body);
            for (int i = 0; i < images.Count; i++)
            {
                string relative = Path.GetRelativePath(Path.GetDirectoryName(destination)!, images[i]);
                string link = Path.IsPathFullyQualified(relative) ? new Uri(images[i]).AbsoluteUri :
                    string.Join("/", relative.Split(Path.DirectorySeparatorChar).Select(Uri.EscapeDataString));
                writer.Write($"\n\n![便签图片 {i + 1}](<{link}>)");
            }
        });
    }

    private static string? Choose(nint owner, string? directory, string basename, string extension, string caption, string type)
    {
        char[] path = new char[32768];
        (basename + "." + extension).AsSpan().CopyTo(path);
        fixed (char* file = path, suffix = extension, folder = directory, title = caption, filter = $"{type} (*.{extension})\0*.{extension}\0\0")
        {
            OpenFileName dialog = new() { Size = (uint)sizeof(OpenFileName), Owner = owner, Title = title, InitialDirectory = folder,
                File = file, MaxFile = (uint)path.Length, Filter = filter, FilterIndex = 1, DefaultExtension = suffix,
                Flags = 0x0208080A }; // DONTADDTORECENT | EXPLORER | PATHMUSTEXIST | NOCHANGEDIR | OVERWRITEPROMPT
            if (!GetSaveFileNameW(ref dialog))
            {
                uint error = CommDlgExtendedError();
                if (error != 0) throw new Win32Exception((int)error);
                return null;
            }
            return new string(file);
        }
    }

    private static void Write(string destination, Action<string> write)
    {
        string temp = Path.Combine(Path.GetDirectoryName(destination)!, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            write(temp);
            File.Move(temp, destination, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    [DllImport("comdlg32", ExactSpelling = true)] private static extern bool GetSaveFileNameW(ref OpenFileName dialog);
    [DllImport("comdlg32")] private static extern uint CommDlgExtendedError();
}
