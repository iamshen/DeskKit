using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;

namespace DeskKit.Host.Rendering;

public readonly record struct FenceMonitor(LayoutDisplay Display, int ScreenX, int ScreenY)
{
    internal Rectangle ScreenBounds => new(ScreenX, ScreenY, Display.Width, Display.Height);

    internal Rectangle WorkBounds
    {
        get
        {
            var (x, y) = ToScreen(Display.WorkArea);
            return new(x, y, (int)Math.Round(Display.WorkArea.Width * Display.DpiScale),
                (int)Math.Round(Display.WorkArea.Height * Display.DpiScale));
        }
    }

    public (int X, int Y) ToScreen(LayoutRect bounds) =>
        (ScreenX + (int)Math.Round(bounds.X * Display.DpiScale), ScreenY + (int)Math.Round(bounds.Y * Display.DpiScale));

    public LayoutRect ToLogical(Rectangle bounds) => new((bounds.X - ScreenX) / Display.DpiScale,
        (bounds.Y - ScreenY) / Display.DpiScale, bounds.Width / Display.DpiScale, bounds.Height / Display.DpiScale);
}

public static unsafe class FenceMonitors
{
    public static FenceMonitor FindForBounds(FenceMonitor[] monitors, Rectangle bounds) => monitors.MaxBy(monitor =>
    {
        var intersection = Rectangle.Intersect(monitor.ScreenBounds, bounds);
        return (long)intersection.Width * intersection.Height;
    });

    internal static FenceMonitor FindAtPoint(FenceMonitor[] monitors, Point point) => monitors.MinBy(monitor =>
    {
        var screen = monitor.ScreenBounds;
        double x = Math.Clamp(point.X, screen.Left, screen.Right - 1) - point.X;
        double y = Math.Clamp(point.Y, screen.Top, screen.Bottom - 1) - point.Y;
        return x * x + y * y;
    });

    public static FenceMonitor[] Read()
    {
        var displays = new List<FenceMonitor>();
        GCHandle state = GCHandle.Alloc(displays);
        try
        {
            if (!EnumDisplayMonitors(0, 0, &AddMonitor, GCHandle.ToIntPtr(state)))
                throw new Win32Exception();
        }
        finally { state.Free(); }
        return [.. displays];
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int AddMonitor(nint monitor, nint unusedDc, Rect* unusedBounds, nint argument)
    {
        MonitorInfo native = new() { Size = (uint)sizeof(MonitorInfo) };
        if (!GetMonitorInfoW(monitor, ref native))
            return 1;
        nint probe = CreateWindowExW(0x80, "STATIC", null, 0x80000000, native.Monitor.Left + 1, native.Monitor.Top + 1,
            1, 1, 0, 0, 0, 0);
        if (probe == 0)
            return 0;
        uint dpi;
        try
        {
            dpi = GetDpiForWindow(probe);
            if (dpi == 0 || MonitorFromWindow(probe, 0) != monitor)
                return 0;
        }
        finally { DestroyWindow(probe); }
        double scale = dpi / 96d;
        Rect bounds = native.Monitor, work = native.Work;
        if (work.Right <= work.Left || work.Bottom <= work.Top)
            return 1;
        string device = new((char*)native.Device);
        var display = new LayoutDisplay(device, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, scale,
            new LayoutRect((work.Left - bounds.Left) / scale, (work.Top - bounds.Top) / scale,
                (work.Right - work.Left) / scale, (work.Bottom - work.Top) / scale), (native.Flags & 1) != 0);
        ((List<FenceMonitor>)GCHandle.FromIntPtr(argument).Target!).Add(new(display, bounds.Left, bounds.Top));
        return 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public Rect Monitor, Work;
        public uint Flags;
        public fixed ushort Device[32]; // WCHAR elements remain 16-bit through P/Invoke.
    }

    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, delegate* unmanaged[Stdcall]<nint, nint, Rect*, nint, int> callback, nint state);
    [DllImport("user32", ExactSpelling = true)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateWindowExW(uint exStyle, string name, string? title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint module, nint parameter);
    [DllImport("user32", ExactSpelling = true)] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern bool DestroyWindow(nint hwnd);
}
