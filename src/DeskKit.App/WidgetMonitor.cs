using System.Drawing;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal readonly unsafe record struct WidgetMonitor(FenceMonitor Monitor, string Pin, string Label)
{
    private const string PinPrefix = "monitor:";

    internal static bool IsPin(string? value) => value?.StartsWith(PinPrefix, StringComparison.Ordinal) == true;

    internal static WidgetMonitor[] Read() =>
        FenceMonitors.Read().Select(Describe).ToArray();

    internal static WidgetMonitor Find(WidgetMonitor[] monitors, string pin) =>
        monitors.FirstOrDefault(display => string.Equals(display.Pin, pin, StringComparison.OrdinalIgnoreCase));

    internal static FenceMonitor Resolve(FenceMonitor[] monitors, string? savedDisplay)
    {
        if (monitors.Length == 0)
            throw new InvalidOperationException("找不到可显示轻办公窗口的显示器。");
        var match = monitors.FirstOrDefault(monitor => string.Equals(
            IsPin(savedDisplay) ? Describe(monitor).Pin : monitor.Display.DeviceId,
            savedDisplay, StringComparison.OrdinalIgnoreCase));
        return match.Display is not null ? match : monitors.FirstOrDefault(m => m.Display.IsPrimary, monitors[0]);
    }

    internal static Rectangle Place(FenceMonitor monitor, LayoutRect logical)
    {
        // Clamp after scaling: rounding the origin and extent separately can cross an odd pixel edge.
        Rectangle work = monitor.WorkBounds;
        double scale = monitor.Display.DpiScale;
        int width = (int)Math.Clamp(Math.Round(Math.Max(1, logical.Width) * scale), 1, work.Width);
        int height = (int)Math.Clamp(Math.Round(Math.Max(1, logical.Height) * scale), 1, work.Height);
        int x = (int)Math.Clamp(monitor.ScreenX + Math.Round(logical.X * scale), work.Left, work.Right - width);
        int y = (int)Math.Clamp(monitor.ScreenY + Math.Round(logical.Y * scale), work.Top, work.Bottom - height);
        return new Rectangle(x, y, width, height);
    }

    private static WidgetMonitor Describe(FenceMonitor monitor)
    {
        string gdiName = monitor.Display.DeviceId;
        string identity = gdiName;
        string name = gdiName[(gdiName.LastIndexOf('\\') + 1)..];
        for (uint index = 0; ; index++)
        {
            var device = new DisplayDevice { Size = (uint)sizeof(DisplayDevice) };
            if (!EnumDisplayDevicesW(gdiName, index, ref device, 1)) // EDD_GET_DEVICE_INTERFACE_NAME
                break;
            if ((device.Flags & 1) == 0 || device.Id[0] == 0) // DISPLAY_DEVICE_ACTIVE
                continue;
            identity = new((char*)device.Id);
            if (device.Description[0] != 0)
                name = new((char*)device.Description);
            break;
        }

        string resolution = $"{monitor.Display.Width}×{monitor.Display.Height}";
        string label = monitor.Display.IsPrimary ? $"主显示器 · {name} · {resolution}" :
            $"{name} · {resolution} · ({monitor.ScreenX}, {monitor.ScreenY})";
        return new(monitor, PinPrefix + identity, label);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayDevice
    {
        public uint Size;
        public fixed ushort Name[32], Description[128];
        public uint Flags;
        public fixed ushort Id[128], Key[128];
    }

    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool EnumDisplayDevicesW(string name, uint index, ref DisplayDevice device, uint flags);
}
