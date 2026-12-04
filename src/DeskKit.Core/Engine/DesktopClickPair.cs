namespace DeskKit.Core.Engine;

public sealed class DesktopClickPair
{
    private bool pending;
    private uint lastTime;
    private int lastX, lastY;

    public bool Press(bool onBlankDesktop, int x, int y, uint timestamp, uint interval, int width, int height)
    {
        if (!onBlankDesktop)
        {
            pending = false;
            return false;
        }

        bool doubleClick = pending && unchecked(timestamp - lastTime) <= interval &&
            Math.Abs((long)x - lastX) * 2 <= width && Math.Abs((long)y - lastY) * 2 <= height;
        pending = !doubleClick;
        if (pending)
        {
            lastTime = timestamp;
            lastX = x;
            lastY = y;
        }
        return doubleClick;
    }
}
