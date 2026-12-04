namespace DeskKit.App;

internal static class NoteExport
{
    public static void SaveImage(nint owner, string original)
    {
        string extension = Path.GetExtension(original).TrimStart('.');
        string? destination = NativeFilePicker.Choose(owner, Path.GetDirectoryName(original), "便签图片", extension, "另存原图", "原始图片");
        if (destination is null || string.Equals(destination, original, StringComparison.OrdinalIgnoreCase)) return;
        Write(destination, temp => File.Copy(original, temp));
    }

    public static void SaveMarkdown(nint owner, string directory, string body, IReadOnlyList<string> images)
    {
        string? destination = NativeFilePicker.Choose(owner, directory, "便签", "md", "导出 Markdown", "Markdown 文档");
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

}
