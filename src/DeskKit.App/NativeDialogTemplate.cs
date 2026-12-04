namespace DeskKit.App;

internal sealed class NativeDialogTemplate : IDisposable
{
    private readonly MemoryStream stream = new();
    private readonly BinaryWriter writer;
    internal NativeDialogTemplate(string title, short width, short height, ushort count)
    {
        writer = new BinaryWriter(stream);
        writer.Write(0x80C80840u);
        writer.Write(0x80u);
        writer.Write(count);
        writer.Write(0);
        writer.Write(width);
        writer.Write(height);
        writer.Write(0);
        Text(title);
        writer.Write((ushort)9);
        Text("Segoe UI");
    }

    private void Text(string text)
    {
        foreach (char character in text)
            writer.Write((ushort)character);
        writer.Write((ushort)0);
    }
    internal void Item(short x, short y, short width, short height, ushort id, ushort kind, string title, uint style, uint extended = 0, string? className = null)
    {
        while ((stream.Position & 3) != 0)
            writer.Write((byte)0);
        writer.Write(style);
        writer.Write(extended);
        writer.Write(x);
        writer.Write(y);
        writer.Write(width);
        writer.Write(height);
        writer.Write(id);
        if (className is null)
        {
            writer.Write(ushort.MaxValue);
            writer.Write(kind);
        }
        else Text(className);
        Text(title);
        writer.Write((ushort)0);
    }
    internal byte[] Bytes() => stream.ToArray();
    public void Dispose() => writer.Dispose();
}
