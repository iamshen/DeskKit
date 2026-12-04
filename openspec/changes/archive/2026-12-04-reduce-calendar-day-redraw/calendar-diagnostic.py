from pathlib import Path
root=Path("src")
host=root/"DeskKit.Host/Rendering"
app=root/"DeskKit.App/CalendarPanel.cs"
probe='''namespace DeskKit.Host.Rendering;

public static class CalendarDrawProbe
{
    public static int Draws, TextLayouts, Binds, Targets, SharedNew, SharedReuse, SharedReleased;
    public static ulong Days;
    public static long Ticks;
    internal static bool Active;
    public static void Flush()
    {
        Console.WriteLine($"calendar_paint draws={Draws} mask={Days} layouts={TextLayouts} binds={Binds} targets={Targets} sharedNew={SharedNew} sharedReuse={SharedReuse} sharedReleased={SharedReleased} ticks={Ticks}");
        Draws = TextLayouts = Binds = Targets = SharedNew = SharedReuse = SharedReleased = 0;
        Days = 0;
        Ticks = 0;
    }
}
'''
(host/"CalendarDrawProbe.cs").write_text(probe,encoding="utf-8")
p=app
t=p.read_text(encoding="utf-8")
t=t.replace('''                case 0x2B:
                    var item''','''                case 0x8230: CalendarDrawProbe.Flush(); return 1;
                case 0x2B:
                    var item''',1)
t=t.replace('''                    var date = panel.firstCell.AddDays(item->Id - 100);
                    panel.drawingIdle.Mark(hwnd);
                    (panel.renderer ??= new()).Draw''','''                    CalendarDrawProbe.Draws++;
                    CalendarDrawProbe.Days |= 1ul << (int)(item->Id - 100);
                    long paintStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                    var date = panel.firstCell.AddDays(item->Id - 100);
                    panel.drawingIdle.Mark(hwnd);
                    (panel.renderer ??= new()).Draw''',1)
t=t.replace('''                    if ((item->State & 0x10) != 0) DrawFocusRect(item->Dc, in item->Bounds);
                    return 1;''','''                    if ((item->State & 0x10) != 0) DrawFocusRect(item->Dc, in item->Bounds);
                    CalendarDrawProbe.Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - paintStarted;
                    return 1;''',1)
p.write_text(t,encoding="utf-8")
p=host/"FenceDrawing.cs"
t=p.read_text(encoding="utf-8")
t=t.replace('''        if (target == null)
        {
            D2D1_RENDER_TARGET_PROPERTIES''','''        if (target == null)
        {
            if (CalendarDrawProbe.Active) CalendarDrawProbe.Targets++;
            D2D1_RENDER_TARGET_PROPERTIES''',1)
t=t.replace('''        target->BindDC(new HDC(dc), &bounds);
        target->SetDpi''','''        if (CalendarDrawProbe.Active) CalendarDrawProbe.Binds++;
        target->BindDC(new HDC(dc), &bounds);
        target->SetDpi''',1)
t=t.replace('''        IDWriteTextLayout* content = null;
        try
        {
            fixed (char* characters = text)''','''        IDWriteTextLayout* content = null;
        try
        {
            if (CalendarDrawProbe.Active) CalendarDrawProbe.TextLayouts++;
            fixed (char* characters = text)''',1)
p.write_text(t,encoding="utf-8")
p=host/"CalendarCellRenderer.cs"
t=p.read_text(encoding="utf-8")
t=t.replace('''        => rows.Drawing.DrawCalendarCell(dc, width, height, dpi, day, lunar, today, selected, adjacent, holiday);''','''    {
        CalendarDrawProbe.Active = true;
        try { rows.Drawing.DrawCalendarCell(dc, width, height, dpi, day, lunar, today, selected, adjacent, holiday); }
        finally { CalendarDrawProbe.Active = false; }
    }''',1)
t=t.replace('''        target->BindDC(new HDC(dc), &bounds);''','''        CalendarDrawProbe.Binds++;
        target->BindDC(new HDC(dc), &bounds);''',1)
p.write_text(t,encoding="utf-8")
p=host/"WidgetRowDrawing.cs"
t=p.read_text(encoding="utf-8")
t=t.replace('''        Drawing = shared ??= new(fenceFormats: false, widgetFormats: true);''','''        if (shared is null) CalendarDrawProbe.SharedNew++;
        else CalendarDrawProbe.SharedReuse++;
        Drawing = shared ??= new(fenceFormats: false, widgetFormats: true);''',1)
t=t.replace('''        shared = null;
        Drawing.Dispose();''','''        shared = null;
        CalendarDrawProbe.SharedReleased++;
        Drawing.Dispose();''',1)
p.write_text(t,encoding="utf-8")
