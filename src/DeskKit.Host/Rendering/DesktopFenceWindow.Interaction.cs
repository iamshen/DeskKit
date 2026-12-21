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
        drag.Handle(Hwnd, message, key, parameter, IsLocked, collapsed, 0, ApplyDragBounds,
            bounds => BoundsCommitted?.Invoke(bounds) ?? standalone, TryDropTitle);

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
