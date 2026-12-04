using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace DeskKit.Host.Rendering;

internal sealed record FenceBackdrop(Rectangle Bounds, int Width, int Height, byte[] Pixels)
{
    private const int MaxRasterSize = 320;
    private const float BlurRadiusDip = 18;
    private static readonly Dictionary<Rectangle, (uint Dpi, FenceBackdrop? Frame)> MonitorCache = [];
    private static long lastReset = -1000;

    internal static void InvalidateDesktop()
    {
        long now = Environment.TickCount64;
        if (now - lastReset < 250)
            return;
        lastReset = now;
        MonitorCache.Clear();
    }

    internal static FenceBackdrop? Desktop(nint window, uint dpi)
    {
        nint monitor = MonitorFromWindow(window, 2); // MONITOR_DEFAULTTONEAREST
        MonitorInfo info = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfoW(monitor, ref info))
            return null;

        Rectangle bounds = BoundsOf(info.Monitor);
        if (!MonitorCache.TryGetValue(bounds, out var cached) || cached.Dpi != dpi)
            MonitorCache[bounds] = cached = (dpi, TryReadDesktop(bounds, dpi));
        return cached.Frame;
    }

    internal static FenceBackdrop? Preview(string path, Rectangle bounds, uint dpi) =>
        TryRead(path, bounds, bounds, dpi, DESKTOP_WALLPAPER_POSITION.DWPOS_STRETCH, 0);

    private static unsafe FenceBackdrop? TryReadDesktop(Rectangle bounds, uint dpi)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10) || CoInitializeEx(0, 2) < 0)
            return null;
        try { return ReadDesktop(bounds, dpi); }
        finally { CoUninitialize(); }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows8.0")]
    private static unsafe FenceBackdrop? ReadDesktop(Rectangle bounds, uint dpi)
    {
        Guid clsid = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");
        Guid iid = new("B92B56A9-8B55-4E14-9A89-0199BBB6F93B");
        if (CoCreateInstance(&clsid, 0, 5, &iid, out nint pointer) < 0)
            return null;

        var wallpaper = (IDesktopWallpaper*)pointer;
        try
        {
            uint count;
            wallpaper->GetMonitorDevicePathCount(&count);
            for (uint index = 0; index < count; index++)
            {
                PWSTR id = default;
                try
                {
                    wallpaper->GetMonitorDevicePathAt(index, &id);
                    RECT monitor;
                    wallpaper->GetMonitorRECT(new PCWSTR(id.Value), &monitor);
                    if (bounds != BoundsOf(monitor))
                        continue;

                    PWSTR file = default;
                    try
                    {
                        wallpaper->GetWallpaper(new PCWSTR(id.Value), &file);
                        if (file.Value == null || *file.Value == '\0')
                            return null;
                        DESKTOP_WALLPAPER_POSITION placement;
                        COLORREF color;
                        wallpaper->GetPosition(&placement);
                        wallpaper->GetBackgroundColor(&color);
                        Rectangle destination = placement == DESKTOP_WALLPAPER_POSITION.DWPOS_SPAN
                            ? new(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79)) : bounds;
                        return TryRead(new string(file.Value), bounds, destination, dpi, placement, color.Value);
                    }
                    finally { Marshal.FreeCoTaskMem((nint)file.Value); }
                }
                finally { Marshal.FreeCoTaskMem((nint)id.Value); }
            }
        }
        catch (COMException) { /* The wallpaper service can disappear during Explorer restart. */ }
        finally { wallpaper->Release(); }
        return null;
    }

    private static FenceBackdrop? TryRead(string path, Rectangle bounds, Rectangle destination, uint dpi,
        DESKTOP_WALLPAPER_POSITION placement, uint color)
    {
        try
        {
            if (bounds.Width <= 0 || bounds.Height <= 0 || destination.Width <= 0 || destination.Height <= 0)
                return null;
            NotePicture image = NotePicture.Read(path, MaxRasterSize * 2, MaxRasterSize * 2, out Size original);
            double scale = Math.Min(1 / 4d, MaxRasterSize / (double)Math.Max(bounds.Width, bounds.Height));
            int width = Math.Max(1, (int)Math.Ceiling(bounds.Width * scale));
            int height = Math.Max(1, (int)Math.Ceiling(bounds.Height * scale));
            var pixels = new byte[width * height * 4];
            Rasterize(image, original, bounds, destination, placement, color, pixels, width, height);

            int radius = Math.Max(1, (int)Math.Round(BlurRadiusDip * dpi / 96 * scale));
            var temporary = new byte[pixels.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                Blur(pixels, temporary, width, height, radius, vertical: false);
                Blur(temporary, pixels, width, height, radius, vertical: true);
            }
            return new(bounds, width, height, pixels);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException or OverflowException)
        {
            return null;
        }
    }

    private static void Rasterize(NotePicture picture, Size original, Rectangle bounds, Rectangle destination,
        DESKTOP_WALLPAPER_POSITION placement, uint color, byte[] pixels, int width, int height)
    {
        double scaleX = destination.Width / (double)original.Width;
        double scaleY = destination.Height / (double)original.Height;
        switch (placement)
        {
            case DESKTOP_WALLPAPER_POSITION.DWPOS_CENTER:
            case DESKTOP_WALLPAPER_POSITION.DWPOS_TILE:
                scaleX = scaleY = 1;
                break;
            case DESKTOP_WALLPAPER_POSITION.DWPOS_FIT:
                scaleX = scaleY = Math.Min(scaleX, scaleY);
                break;
            case DESKTOP_WALLPAPER_POSITION.DWPOS_FILL:
            case DESKTOP_WALLPAPER_POSITION.DWPOS_SPAN:
                scaleX = scaleY = Math.Max(scaleX, scaleY);
                break;
        }

        bool tile = placement == DESKTOP_WALLPAPER_POSITION.DWPOS_TILE;
        double originX = tile ? destination.Left : destination.Left + (destination.Width - original.Width * scaleX) / 2;
        double originY = tile ? destination.Top : destination.Top + (destination.Height - original.Height * scaleY) / 2;
        byte backgroundRed = (byte)color, backgroundGreen = (byte)(color >> 8), backgroundBlue = (byte)(color >> 16);
        for (int y = 0; y < height; y++)
        {
            double v = (bounds.Top + (y + .5) * bounds.Height / height - originY) / (scaleY * original.Height);
            if (tile)
                v -= Math.Floor(v);
            for (int x = 0; x < width; x++)
            {
                double u = (bounds.Left + (x + .5) * bounds.Width / width - originX) / (scaleX * original.Width);
                if (tile)
                    u -= Math.Floor(u);
                int destinationPixel = (y * width + x) * 4;
                if (u is >= 0 and < 1 && v is >= 0 and < 1)
                {
                    int source = ((int)(v * picture.Height) * picture.Width + (int)(u * picture.Width)) * 4;
                    pixels[destinationPixel] = picture.Bgra[source];
                    pixels[destinationPixel + 1] = picture.Bgra[source + 1];
                    pixels[destinationPixel + 2] = picture.Bgra[source + 2];
                }
                else
                {
                    pixels[destinationPixel] = backgroundBlue;
                    pixels[destinationPixel + 1] = backgroundGreen;
                    pixels[destinationPixel + 2] = backgroundRed;
                }
                pixels[destinationPixel + 3] = 255;
            }
        }
    }

    private static void Blur(byte[] source, byte[] destination, int width, int height, int radius, bool vertical)
    {
        int length = vertical ? height : width;
        int lines = vertical ? width : height;
        int step = vertical ? width * 4 : 4;
        int divisor = radius * 2 + 1;
        for (int line = 0; line < lines; line++)
        {
            int offset = vertical ? line * 4 : line * width * 4;
            for (int channel = 0; channel < 3; channel++)
            {
                int start = offset + channel;
                int sum = 0;
                for (int sample = -radius; sample <= radius; sample++)
                    sum += source[start + Math.Clamp(sample, 0, length - 1) * step];
                for (int position = 0; position < length; position++)
                {
                    destination[start + position * step] = (byte)((sum + divisor / 2) / divisor);
                    int leaving = Math.Max(0, position - radius);
                    int entering = Math.Min(length - 1, position + radius + 1);
                    sum += source[start + entering * step] - source[start + leaving * step];
                }
            }
        }
    }

    private static Rectangle BoundsOf(RECT rect) => Rectangle.FromLTRB(rect.left, rect.top, rect.right, rect.bottom);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public RECT Monitor, WorkArea;
        public uint Flags;
    }

    [DllImport("user32")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32")] private static extern int GetSystemMetrics(int metric);
    [DllImport("ole32")] private static extern int CoInitializeEx(nint reserved, uint mode);
    [DllImport("ole32")] private static extern void CoUninitialize();
    [DllImport("ole32")] private static extern unsafe int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, out nint instance);
}
