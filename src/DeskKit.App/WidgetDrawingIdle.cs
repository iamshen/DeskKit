using System.Runtime.InteropServices;

namespace DeskKit.App;

internal struct WidgetDrawingIdle
{
    internal const nuint Timer = 0xD127;
    private const int Delay = 1000;
    private long drewAt;

    internal void Mark(nint window)
    {
        if (drewAt == 0 && SetTimer(window, Timer, Delay, 0) == 0)
            return;
        drewAt = Environment.TickCount64;
    }

    internal bool ShouldRelease(nint window)
    {
        if (drewAt == 0)
            return false;
        long remaining = Delay - (Environment.TickCount64 - drewAt);
        if (remaining > 0)
        {
            SetTimer(window, Timer, (uint)remaining, 0);
            return false;
        }
        KillTimer(window, Timer);
        drewAt = 0;
        return true;
    }

    [DllImport("user32")] private static extern nuint SetTimer(nint hwnd, nuint id, uint interval, nint callback);
    [DllImport("user32")] private static extern bool KillTimer(nint hwnd, nuint id);
}
