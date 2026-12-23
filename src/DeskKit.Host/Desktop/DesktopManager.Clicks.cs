using DrawingPoint = System.Drawing.Point;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Desktop;

public static unsafe partial class DesktopManager
{
    public static bool IsBlankDesktopPoint(DrawingPoint position)
    {
        nint hit = WindowFromPoint(position);
        nint host = Volatile.Read(ref mountedWindow);
        if (host == 0 || hit == 0) return false;
        if (hit == host) return true;
        if (ClassOf(hit) is not ("Progman" or "WorkerW" or "SHELLDLL_DefView")) return false;
        return Locate() is Layer layer &&
            (hit == layer.Parent || hit == layer.Icons || hit == layer.Wallpaper);
    }

    public static void ClearHiddenIconSelection() => DesktopIconPreference.ClearHiddenSelection(_iconList);

    [DllImport("user32")] private static extern nint WindowFromPoint(DrawingPoint point);
}
