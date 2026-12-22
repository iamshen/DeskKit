using System.Drawing;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    private readonly FenceDrag drag = new();

    private bool locked;
    public bool IsLocked
    {
        get => locked;
        set
        {
            if (locked == value) return;
            locked = value;
            if (lockButton != 0) SetWindowTextW(lockButton, locked ? "解锁格子（已锁定）" : "锁定格子");
            Redraw();
        }
    }
    public Func<Rectangle, bool>? BoundsCommitted { get; set; }
    public Func<System.Drawing.Point, bool>? TryDropTitle { get; set; }

    private bool HandlePositionMessage(uint message, nuint key, nint parameter) =>
        drag.Handle(Hwnd, message, key, parameter, IsLocked || rollup.IsClipped, collapsed, ApplyDragBounds,
            bounds => BoundsCommitted?.Invoke(bounds) ?? standalone, TryDropTitle);

    private FenceDrag.Edge ResizeEdge(Point client) => IsLocked || rollup.IsClipped
        ? FenceDrag.Edge.Move
        : FenceDrag.HitTest(client.X, client.Y, width, height, (int)dpi, collapsed);

    private bool SetPositionCursor(nuint window, nint message)
    {
        // The system forwards child controls' WM_SETCURSOR to their parent. Leave their cursor alone.
        if ((nint)window != Hwnd || (ushort)(long)message != 1) // HTCLIENT
            return false;
        FenceDrag.Edge edge = FenceDrag.Edge.Move;
        if (GetCapture() == 0 && GetCursorPos(out Point cursor) && ScreenToClient(Hwnd, ref cursor))
            edge = ResizeEdge(cursor);
        drag.UpdateCursor(edge);
        return true;
    }

    private bool OnResizeEdge(nint screenPosition)
    {
        Point point = MousePoint(screenPosition);
        return ScreenToClient(Hwnd, ref point) && ResizeEdge(point) != FenceDrag.Edge.Move;
    }

    private void ApplyDragBounds(Rectangle bounds, double scale)
    {
        requestedWidth = bounds.Width / scale;
        if (!collapsed)
            requestedHeight = bounds.Height / scale;
        FenceDrag.Place(Hwnd, bounds);
        if (bounds.Width != width || bounds.Height != height)
            Redraw();
    }
}
