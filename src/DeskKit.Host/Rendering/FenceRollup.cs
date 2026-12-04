using System.Drawing;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

// System owns the region after SetWindowRgn succeeds.
public sealed class FenceRollup
{
    private const nuint DelayTimer = 0xDA01, AnimationTimer = 0xDA02;
    private const int RevealDelay = 120, AnimationDuration = 120;
    internal enum Side { None, Top, Left, Right }
    private Side side;
    private double progress, startProgress, destination;
    private long started;
    private long due;
    private bool inside;
    private bool animating;

    public bool AutoCollapse { get; set; }
    public bool EdgeAutoHide { get; set; }
    public int CollapseDelay { get; set; }
    internal bool Enabled => AutoCollapse || EdgeAutoHide;
    public bool IsClipped => progress > 0;
    internal Side EdgeStrip => IsClipped ? side : Side.None;

    public void Enter(nint hwnd)
    {
        if (!Enabled || inside) return;
        inside = true;
        CancelDelay(hwnd);
        if (destination > progress)
        {
            KillTimer(hwnd, AnimationTimer);
            animating = false;
        }
        if (IsClipped)
            ScheduleDelay(hwnd, RevealDelay);
    }

    public void Leave(nint hwnd)
    {
        inside = false;
        CancelDelay(hwnd);
        if (Enabled)
            ScheduleDelay(hwnd, CollapseDelay);
    }

    public bool Tick(nint hwnd, nuint timer)
    {
        if (timer == DelayTimer)
        {
            if (due == 0)
                return true;
            long remaining = due - Environment.TickCount64;
            if (remaining > 0)
            {
                SetTimer(hwnd, DelayTimer, (uint)remaining, 0);
                return true;
            }
            CancelDelay(hwnd);
            if (GetCapture() == hwnd)
            {
                ScheduleDelay(hwnd, 50);
                return true;
            }
            if (!inside)
            {
                side = EdgeAutoHide ? EdgeAt(hwnd) : Side.None;
                if (side == Side.None && !AutoCollapse)
                {
                    Reset(hwnd);
                    return true;
                }
            }
            startProgress = progress;
            destination = inside ? 0 : 1;
            if (startProgress == destination)
                return true;
            started = Environment.TickCount64;
            animating = SetTimer(hwnd, AnimationTimer, 16, 0) != 0;
            return true;
        }
        if (timer != AnimationTimer) return false;
        if (!animating) return true;
        double time = Math.Clamp((Environment.TickCount64 - started) / (double)AnimationDuration, 0, 1);
        progress = startProgress + (destination - startProgress) * time;
        Apply(hwnd);
        if (time >= 1)
        {
            KillTimer(hwnd, AnimationTimer);
            animating = false;
        }
        return true;
    }

    public void Reset(nint hwnd)
    {
        CancelDelay(hwnd);
        KillTimer(hwnd, AnimationTimer);
        bool clipped = IsClipped;
        progress = startProgress = destination = 0;
        side = Side.None;
        inside = false;
        animating = false;
        if (clipped)
            SetWindowRgn(hwnd, 0, true);
    }

    private void ScheduleDelay(nint hwnd, int delay)
    {
        due = Environment.TickCount64 + delay;
        SetTimer(hwnd, DelayTimer, (uint)Math.Max(1, delay), 0);
    }

    private void CancelDelay(nint hwnd)
    {
        if (due != 0)
            KillTimer(hwnd, DelayTimer);
        due = 0;
    }

    internal bool Contains(nint hwnd, int screenX, int screenY)
    {
        if (!GetWindowRect(hwnd, out Rect frame)) return false;
        Rectangle region = Clip(frame.Right - frame.Left, frame.Bottom - frame.Top, GetDpiForWindow(hwnd));
        return region.Contains(screenX - frame.Left, screenY - frame.Top);
    }

    internal int EdgeDistance { get; set; } = 1;

    private Side EdgeAt(nint hwnd)
    {
        if (!GetWindowRect(hwnd, out Rect frame)) return Side.None;
        var monitor = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref monitor)) return Side.None;
        int tolerance = Math.Max(1, (int)Math.Round(EdgeDistance * GetDpiForWindow(hwnd) / 96d));
        if (Math.Abs(frame.Top - monitor.Work.Top) <= tolerance) return Side.Top;
        if (Math.Abs(frame.Left - monitor.Work.Left) <= tolerance) return Side.Left;
        if (Math.Abs(frame.Right - monitor.Work.Right) <= tolerance) return Side.Right;
        return Side.None;
    }

    private void Apply(nint hwnd)
    {
        if (progress <= 0)
        {
            SetWindowRgn(hwnd, 0, true);
            return;
        }
        if (!GetWindowRect(hwnd, out Rect rect)) return;
        Rectangle clip = Clip(rect.Right - rect.Left, rect.Bottom - rect.Top, GetDpiForWindow(hwnd));
        nint region = CreateRectRgn(clip.Left, clip.Top, clip.Right, clip.Bottom);
        if (region != 0 && SetWindowRgn(hwnd, region, true) == 0) DeleteObject(region);
    }

    private Rectangle Clip(int width, int height, uint dpi)
    {
        if (!IsClipped)
            return new Rectangle(0, 0, width, height);

        int target = Math.Max(1, (int)Math.Round((side == Side.None ? FenceTokens.Header : FenceTokens.EdgeStrip) * dpi / 96d));
        if (side is Side.Left or Side.Right)
        {
            int shown = Math.Clamp((int)Math.Round(width - (width - target) * progress), 1, Math.Max(1, width));
            return new Rectangle(side == Side.Right ? width - shown : 0, 0, shown, height);
        }

        int bottom = Math.Clamp((int)Math.Round(height - (height - target) * progress), 1, Math.Max(1, height));
        return new Rectangle(0, 0, width, bottom);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public uint Size; public Rect Monitor, Work; public uint Flags; }
    [DllImport("user32")] private static extern nint GetCapture();
    [DllImport("user32")] private static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32")] private static extern nuint SetTimer(nint hwnd, nuint id, uint milliseconds, nint proc);
    [DllImport("user32")] private static extern bool KillTimer(nint hwnd, nuint id);
    [DllImport("user32")] private static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);
    [DllImport("gdi32")] private static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint item);
}
