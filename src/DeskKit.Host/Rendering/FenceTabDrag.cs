using System.Drawing;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

internal sealed class FenceTabDrag
{
    private const uint LeftDown = 0x201, LeftUp = 0x202, DoubleClick = 0x203, MouseMove = 0x200;
    private const uint CaptureChanged = 0x215, CancelMode = 0x1F, KeyDown = 0x100;

    private string? pressed;
    private Point origin;
    private bool moved;

    internal bool Handle(nint window, uint message, nuint key, nint parameter, string? hitTab,
        bool canDetach, Action<string> select, Action<string, Point> detach)
    {
        if (message == DoubleClick && hitTab is not null)
            return true;
        if (message == LeftDown && hitTab is not null)
        {
            SetFocus(window);
            SetCapture(window);
            if (GetCapture() != window)
                return false;
            pressed = hitTab;
            origin = ClientPoint(parameter);
            moved = false;
            return true;
        }

        if (pressed is not string tab)
            return false;
        if (message == CaptureChanged || message == CancelMode || (message == KeyDown && key == 27))
        {
            ClearCapture(window);
            return true;
        }
        if (message != MouseMove && message != LeftUp)
            return false;

        Point point = ClientPoint(parameter);
        uint dpi = GetDpiForWindow(window);
        moved |= Math.Abs(point.X - origin.X) >= Math.Max(1, GetSystemMetricsForDpi(68, dpi)) ||
            Math.Abs(point.Y - origin.Y) >= Math.Max(1, GetSystemMetricsForDpi(69, dpi));
        if (message == MouseMove)
            return true;

        ClearCapture(window);
        if (!moved && hitTab == tab)
            select(tab);
        else if (moved && canDetach && GetClientRect(window, out var bounds) &&
            (point.X < 0 || point.Y < 0 || point.X >= bounds.Right || point.Y >= bounds.Bottom) &&
            ClientToScreen(window, ref point))
            detach(tab, point);
        return true;
    }

    private void ClearCapture(nint window)
    {
        pressed = null;
        if (GetCapture() == window)
            ReleaseCapture();
    }

    private static Point ClientPoint(nint parameter) => new((short)(long)parameter, (short)((long)parameter >> 16));

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32")] private static extern nint SetFocus(nint window);
    [DllImport("user32")] private static extern nint SetCapture(nint window);
    [DllImport("user32")] private static extern nint GetCapture();
    [DllImport("user32")] private static extern bool ReleaseCapture();
    [DllImport("user32")] private static extern bool GetClientRect(nint window, out Rect bounds);
    [DllImport("user32")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32")] private static extern int GetSystemMetricsForDpi(int metric, uint dpi);
}
