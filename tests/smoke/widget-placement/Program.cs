using System.Drawing;
using DeskKit.App;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;

var primary = new FenceMonitor(new LayoutDisplay("DeskKitTestMain", 1920, 1080, 1,
    new LayoutRect(0, 0, 1920, 1040), true), 0, 0);
const string pin = "monitor:DeskKitTestSecondary";
int cases = 0;
foreach (double scale in new[] { 1.5, 1.25, 1.75, 2, 1 })
foreach (int inset in new[] { 0, 37 })
{
    var work = new Rectangle(-1920 + inset, -1080 + inset, 1919 - inset, 1039 - inset);
    var secondary = new FenceMonitor(new LayoutDisplay("DeskKitTestSecondary", 1920, 1080, scale,
        new LayoutRect(inset / scale, inset / scale, work.Width / scale, work.Height / scale)), -1920, -1080);
    if (WidgetMonitor.Resolve([secondary, primary], pin) != secondary ||
        WidgetMonitor.Resolve([primary], pin) != primary ||
        WidgetMonitor.Resolve([primary, secondary], pin) != secondary)
        throw new Exception("Pin selection, fallback or return failed");

    foreach (int size in new[] { 321, 319, 320, 322, 2048 })
    foreach (int offset in new[] { 65535, -300, 100 })
    {
        var bounds = WidgetMonitor.Place(secondary, new LayoutRect(offset, offset, size, size));
        if (!work.Contains(bounds))
            throw new Exception($"scale={scale} work={work} result={bounds}");
        int pixels = (int)Math.Round(size * scale);
        if (bounds.Width != Math.Min(work.Width, pixels) || bounds.Height != Math.Min(work.Height, pixels))
            throw new Exception("Size changed");
        if (offset == 65535 && (bounds.Right != work.Right || bounds.Bottom != work.Bottom))
            throw new Exception("Gap at edge");
        if (offset == 100 && size == 320 && bounds.Location != new Point(-1920 + (int)(100 * scale), -1080 + (int)(100 * scale)))
            throw new Exception("Interior moved");
        if (WidgetMonitor.Place(secondary, secondary.ToLogical(bounds)) != bounds)
            throw new Exception("Round trip drift");
        cases++;
    }
}
Console.WriteLine($"PASS {cases} placements and pin fallback/return on simulated displays");
