using System.Runtime.InteropServices;

namespace DeskKit.App;

internal struct DesktopWidgetVisibility
{
    private bool hidden;

    public readonly bool IsHidden => hidden;

    public void Apply(nint window, bool show)
    {
        if (window == 0) return;
        if (show)
        {
            if (hidden)
                ShowWindow(window, 8); // SW_SHOWNA: restore without taking focus.
            hidden = false;
        }
        else if (WidgetLiveSync.WindowEnabled(window) && ShowWindow(window, 0))
        {
            hidden = true;
        }
    }

    [DllImport("user32", ExactSpelling = true)] private static extern bool ShowWindow(nint hwnd, int command);
}
