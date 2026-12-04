using System.Runtime.InteropServices;
using DeskKit.Core;

namespace DeskKit.Host.Desktop;

public static unsafe partial class DesktopManager
{
    private static nint mountedWindow;

    public static HostWindowStatus GetStatus()
    {
        nint hwnd = Volatile.Read(ref mountedWindow);
        if (hwnd == 0 || !IsWindow(hwnd) || GetWindowThreadProcessId(hwnd, out uint owner) == 0 ||
            owner != (uint)Environment.ProcessId || ClassOf(hwnd) != WindowClass)
            return new(hwnd, string.Empty, false, false);

        nint parent = GetParent(hwnd);
        string parentClass = ClassOf(parent);
        bool bottomLayer = IsWindowVisible(hwnd) && Locate() is Layer layer && parent == layer.Parent &&
            Above(layer.Icons, hwnd) && (layer.Wallpaper == 0 || Above(hwnd, layer.Wallpaper));

        if (Volatile.Read(ref mountedWindow) != hwnd || !IsWindow(hwnd))
            return new(hwnd, string.Empty, false, false);

        return new(hwnd, parentClass, true, bottomLayer);
    }

    [DllImport("user32", ExactSpelling = true)]
    private static extern bool IsWindowVisible(nint hwnd);
}
