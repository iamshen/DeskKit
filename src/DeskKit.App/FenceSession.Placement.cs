using System.Drawing;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
    public Func<IEnumerable<nint>>? WidgetWindows { get; set; }
    internal IEnumerable<nint> FenceWindows => views.Select(view => view.Window.Hwnd);

    private IEnumerable<LayoutRect> WidgetBounds(FenceMonitor monitor)
    {
        foreach (nint window in WidgetWindows?.Invoke() ?? [])
        {
            if (window == 0 || !IsWindowVisible(window) || !GetWindowRect(window, out var rect)) continue;
            var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (bounds.IntersectsWith(monitor.WorkBounds)) yield return monitor.ToLogical(bounds);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PlacementRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32")] private static extern bool GetWindowRect(nint window, out PlacementRect rect);
}
