namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    private readonly FenceRollup rollup = new();

    public event Action? CollapseRequested;

    public bool CanAcceptFileDrop => shown && !collapsed && !rollup.IsClipped &&
        rollup.EdgeStrip == FenceRollup.Side.None;

    public void ConfigureRollup(bool autoCollapse, bool edgeAutoHide, int collapseDelayMs, int edgeDistance)
    {
        rollup.AutoCollapse = !collapsed && autoCollapse;
        rollup.EdgeAutoHide = edgeAutoHide;
        rollup.EdgeDistance = edgeDistance;
        rollup.CollapseDelay = collapseDelayMs;
        ResumeRollup();
    }

    private void ResumeRollup()
    {
        if (!shown || !rollup.Enabled)
            return;

        if (GetCursorPos(out Point cursor) && rollup.Contains(Hwnd, cursor.X, cursor.Y))
            SetHovered(true);
        else
            rollup.Leave(Hwnd);
    }

    private void SetHovered(bool isInside)
    {
        if (entered == isInside)
            return;

        Point pointer = default;
        bool hasCursor = isInside && GetCursorPos(out pointer);
        bool cursorInside = hasCursor && rollup.Contains(Hwnd, pointer.X, pointer.Y);
        if (hasCursor && !cursorInside && rollup.Enabled)
            return;

        entered = isInside;
        FadeHeaderActions(isInside);
        if (isInside)
        {
            if (cursorInside)
            {
                TrackMouse leave = new() { Size = (uint)sizeof(TrackMouse), Flags = 2, Window = Hwnd };
                TrackMouseEvent(ref leave);
            }
            hover = -2;
            rollup.Enter(Hwnd);
        }
        else
        {
            hover = -1;
            if (renameEdit == 0) rollup.Leave(Hwnd);
        }
    }

    private bool HandleRollupMessage(uint message, nuint wParam, nint lParam)
    {
        if (message == 0x0113) // WM_TIMER
        {
            var oldEdge = rollup.EdgeStrip;
            bool wasClipped = rollup.IsClipped;
            if (!rollup.Tick(Hwnd, wParam))
                return false;

            if (oldEdge != rollup.EdgeStrip || wasClipped != rollup.IsClipped)
                Redraw();
            return true;
        }

        if (message is not (0x0201 or 0x0203)) // WM_LBUTTONDOWN / WM_LBUTTONDBLCLK
            return false;
        if (rollup.EdgeStrip != FenceRollup.Side.None)
            return true;
        if (message != 0x0203 || CollapseRequested is null || dpi == 0)
            return false;

        int x = unchecked((short)(long)lParam);
        int y = unchecked((short)((long)lParam >> 16));
        if (x < 0 || x >= width || y < 0 || y >= height || y * 96f / dpi >= FenceTokens.Header)
            return false;

        if (ResizeEdge(new Point { X = x, Y = y }) == FenceDrag.Edge.Move)
            CollapseRequested();
        return true;
    }
}
