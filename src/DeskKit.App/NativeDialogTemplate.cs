namespace DeskKit.App;

internal sealed class NativeDialogTemplate : IDisposable
{
    private readonly MemoryStream stream = new();
    private readonly BinaryWriter writer;
    private readonly bool widget;
    private readonly short width, height;
    internal NativeDialogTemplate(string title, short width, short height, ushort count, bool desktopWidget = false)
    {
        widget = desktopWidget;
        this.width = width;
        this.height = height;
        writer = new BinaryWriter(stream);
        writer.Write(0x80C80840u);
        writer.Write(desktopWidget ? 0x80u : 0u); // WS_EX_TOOLWINDOW gives captioned dialogs a miniature close button.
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
        writer.Write(!widget && kind == 0x85 ? style | NativeControls.ComboRows : style);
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
    internal void Actions(string primary)
    {
        const short margin = 8, gap = 5, buttonWidth = 46, buttonHeight = 16;
        short cancel = (short)(width - margin - buttonWidth);
        short top = (short)(height - margin - buttonHeight);
        Item((short)(cancel - gap - buttonWidth), top, buttonWidth, buttonHeight, 1, 0x80, primary, 0x50010001);
        Item(cancel, top, buttonWidth, buttonHeight, 2, 0x80, "取消", 0x50010000);
    }

    internal byte[] Bytes() => stream.ToArray();
    public void Dispose() => writer.Dispose();
}
