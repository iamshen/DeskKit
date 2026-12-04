namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private static byte[] BuildTemplate()
    {
        const uint visibleChild = 0x50000000, tabStop = 0x10000;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        void Text(string text)
        {
            foreach (char character in text)
                writer.Write((ushort)character);
            writer.Write((ushort)0);
        }
        void Item(short x, short y, short width, short height, ushort id, ushort kind, string title, uint style, uint extended = 0)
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
            writer.Write(ushort.MaxValue);
            writer.Write(kind);
            Text(title);
            writer.Write((ushort)0);
        }


        writer.Write(0x80C80840u);
        writer.Write(0x80u);
        writer.Write((ushort)55);
        writer.Write(0);
        writer.Write((short)252);
        writer.Write((short)267);
        writer.Write(0);
        Text("桌面月历");
        writer.Write((ushort)9);
        Text("Segoe UI");
        Item(5, 5, 38, 15, 1, 0x80, "上个月", visibleChild | tabStop);
        Item(49, 7, 98, 14, 4, 0x82, "", visibleChild | 1);
        Item(153, 5, 40, 15, 2, 0x80, "下个月", visibleChild | tabStop);
        Item(200, 5, 45, 15, 3, 0x80, "今天", visibleChild | tabStop);
        for (int i = 0; i < 7; i++)
            Item((short)(4 + i * 35), 23, 35, 12, (ushort)(20 + i), 0x82, "一二三四五六日"[i].ToString(), visibleChild | 1);
        for (int i = 0; i < 42; i++)
            Item((short)(4 + i % 7 * 35), (short)(37 + i / 7 * 28), 35, 28,
                (ushort)(100 + i), 0x80, "", visibleChild | tabStop | 0xB);
        Item(5, 209, 240, 12, 5, 0x82, "当日日程", visibleChild);
        Item(5, 223, 240, 39, 6, 0x83, "", visibleChild | tabStop | 0x200000 | 0x100);
        return stream.ToArray();
    }
}
