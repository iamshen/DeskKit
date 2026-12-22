using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

/// <summary>Moves a fence in its actual parent coordinate space and commits completed gestures.</summary>
internal sealed class FenceDrag
{
    [Flags]
    internal enum Edge { Move = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

    private const uint LeftDown = 0x201, LeftUp = 0x202, MouseMove = 0x200;
    private const uint CaptureChanged = 0x215, CancelMode = 0x1F, KeyDown = 0x100;
    private Point origin, lastPoint;
    private Rectangle initial;
    private FenceMonitor[] monitors = [];
    private FenceMonitor initialMonitor;
    private Edge edge;
    private bool active;
    private bool moved;

    internal bool Handle(nint window, uint message, nuint key, nint parameter, bool locked,
        bool collapsed, Action<Rectangle, double> place, Func<Rectangle, bool> commit, Func<Point, bool>? tryMerge)
    {
        if (message == LeftDown && !locked && !active)
        {
            if (!TryReadGeometry(window, parameter, out var down, out initial))
                return false;
            int dpi = (int)GetDpiForWindow(window);
            int x = down.X - initial.Left, y = down.Y - initial.Top;
            if (x < 0 || y < 0 || x >= initial.Width || y >= initial.Height)
                return false;
            edge = HitTest(x, y, initial.Width, initial.Height, dpi, collapsed);
            if (edge == Edge.Move && y >= Scale(32, dpi))
                return false;

            try { monitors = FenceMonitors.Read(); }
            catch (Win32Exception) { return false; }
            if (monitors.Length == 0)
                return false;
            initialMonitor = FenceMonitors.FindForBounds(monitors, initial);
            lastPoint = origin = down;
            moved = false;
            SetFocus(window);
            SetCapture(window);
            active = GetCapture() == window;
            if (active)
                ApplyCursor(edge);
            return active;
        }

        if (!active)
            return false;
        if (locked || message == CaptureChanged || message == CancelMode || (message == KeyDown && key == 27))
        {
            End(window, false, place, commit);
            return true;
        }
        if (message == LeftUp)
        {
            if (moved && edge == Edge.Move && tryMerge is not null)
            {
                active = false;
                if (GetCapture() == window)
                    ReleaseCapture();
                if (tryMerge(lastPoint)) return true;
            }
            End(window, true, place, commit);
            return true;
        }
        if (message != MouseMove || !TryReadGeometry(window, parameter, out var pointer, out _))
            return false;
        lastPoint = pointer;
        int dx = pointer.X - origin.X, dy = pointer.Y - origin.Y;
        int windowDpi = (int)GetDpiForWindow(window);
        if (!moved && Math.Abs(dx) < GetSystemMetricsForDpi(68, (uint)windowDpi) &&
            Math.Abs(dy) < GetSystemMetricsForDpi(69, (uint)windowDpi))
            return true;
        moved = true;
        var monitor = edge == Edge.Move ? FenceMonitors.FindAtPoint(monitors, pointer) : initialMonitor;
        double scale = monitor.Display.DpiScale;
        var result = Arrange(pointer, dx, dy, monitor.WorkBounds, scale);
        place(result, scale);
        return true;
    }

    private Rectangle Arrange(Point pointer, int dx, int dy, Rectangle area, double scale)
    {
        int dpi = (int)Math.Round(scale * 96);
        int grid = Scale(8, dpi);
        int Snap(int value, int start, int end)
        {
            if (Math.Abs(value - start) <= grid) return start;
            if (Math.Abs(value - end) <= grid) return end;
            return Math.Clamp(start + (int)Math.Round((value - start) / (double)grid) * grid, start, end);
        }

        if (edge == Edge.Move)
        {
            double factor = scale / initialMonitor.Display.DpiScale;
            int width = Math.Clamp((int)Math.Round(initial.Width * factor), 1, area.Width);
            int height = Math.Clamp((int)Math.Round(initial.Height * factor), 1, area.Height);
            int x = pointer.X - (int)Math.Round((origin.X - initial.Left) * factor);
            int y = pointer.Y - (int)Math.Round((origin.Y - initial.Top) * factor);
            return new Rectangle(Snap(x, area.Left, area.Right - width),
                Snap(y, area.Top, area.Bottom - height), width, height);
        }

        int left = initial.Left, right = initial.Right, top = initial.Top, bottom = initial.Bottom;
        int minWidth = Math.Min(Scale(76 + 16, dpi), area.Width);
        int minHeight = Math.Min(Scale(32 + 16, dpi), area.Height);
        if ((edge & Edge.Left) != 0) left = Math.Min(right - minWidth, Snap(left + dx, area.Left, area.Right));
        if ((edge & Edge.Right) != 0) right = Math.Max(left + minWidth, Snap(right + dx, area.Left, area.Right));
        if ((edge & Edge.Top) != 0) top = Math.Min(bottom - minHeight, Snap(top + dy, area.Top, area.Bottom));
        if ((edge & Edge.Bottom) != 0) bottom = Math.Max(top + minHeight, Snap(bottom + dy, area.Top, area.Bottom));
        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    private void End(nint window, bool accept, Action<Rectangle, double> place, Func<Rectangle, bool> commit)
    {
        active = false;
        if (GetCapture() == window)
            ReleaseCapture();
        ApplyCursor(Edge.Move);
        if (!moved) return;
        if (!accept || !GetWindowRect(window, out var bounds) || !commit(bounds.Rectangle))
            place(initial, initialMonitor.Display.DpiScale);
    }

    internal static Edge HitTest(int x, int y, int width, int height, int dpi, bool collapsed)
    {
        if (x < 0 || y < 0 || x >= width || y >= height || dpi <= 0)
            return Edge.Move;

        int margin = Scale(8, dpi);
        Edge result = Edge.Move;
        if (x < margin) result |= Edge.Left;
        else if (x >= width - margin) result |= Edge.Right;
        if (!collapsed)
        {
            if (y < margin) result |= Edge.Top;
            else if (y >= height - margin) result |= Edge.Bottom;
        }
        return result;
    }

    internal void UpdateCursor(Edge hoverEdge) => ApplyCursor(active ? edge : hoverEdge);

    internal static int CursorId(Edge direction) => direction switch
    {
        Edge.Left or Edge.Right => 32644, // IDC_SIZEWE
        Edge.Top or Edge.Bottom => 32645, // IDC_SIZENS
        Edge.Top | Edge.Left or Edge.Bottom | Edge.Right => 32642, // IDC_SIZENWSE
        Edge.Top | Edge.Right or Edge.Bottom | Edge.Left => 32643, // IDC_SIZENESW
        _ => 32512 // IDC_ARROW
    };

    private static void ApplyCursor(Edge direction) => SetCursor(LoadCursorW(0, CursorId(direction)));

    private static int Scale(int dip, int dpi) => Math.Max(1, (dip * dpi + 48) / 96);

    private static bool TryReadGeometry(nint window, nint parameter, out Point point, out Rectangle bounds)
    {
        point = new Point((short)(long)parameter, (short)((long)parameter >> 16));
        bool found = GetWindowRect(window, out var rect);
        bounds = rect.Rectangle;
        return found && ClientToScreen(window, ref point);
    }

    internal static void Place(nint window, Rectangle bounds)
    {
        var position = bounds.Location;
        if ((GetWindowLongW(window, -16) & 0x40000000) != 0 &&
            !ScreenToClient(GetParent(window), ref position))
            return;
        SetWindowPos(window, 0, position.X, position.Y, bounds.Width, bounds.Height, 0x0014);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle Rectangle => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [DllImport("user32", ExactSpelling = true)] private static extern nint LoadCursorW(nint instance, nint cursor);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetCursor(nint cursor);
    [DllImport("user32")] private static extern nint GetCapture();
    [DllImport("user32")] private static extern nint SetFocus(nint window);
    [DllImport("user32")] private static extern nint SetCapture(nint window);
    [DllImport("user32")] private static extern bool ReleaseCapture();
    [DllImport("user32")] private static extern nint GetParent(nint window);
    [DllImport("user32")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32")] private static extern bool ScreenToClient(nint window, ref Point point);
    [DllImport("user32")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32")] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32")] private static extern int GetSystemMetricsForDpi(int metric, uint dpi);
}
