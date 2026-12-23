namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    public event Action<string, int, int>? ItemMenuRequested;

    public void ClearSelection()
    {
        if (selection < 0) return;
        selection = -1;
        Redraw();
    }

    private bool ShowContextMenu(nint parameter)
    {
        if (dpi == 0)
            return false;

        Point screen;
        int index;
        bool header;
        if (parameter == -1)
        {
            index = !collapsed && selection >= 0 && selection < items.Count ? selection : -1;
            screen = index >= 0 ? ItemMenuAnchor(index) : default;
            if (!ClientToScreen(Hwnd, ref screen))
                return false;
            header = index < 0;
        }
        else
        {
            screen = MousePoint(parameter);
            Point client = screen;
            if (!ScreenToClient(Hwnd, ref client))
                return false;
            index = Hit(client);
            header = client.X >= 0 && client.X < width && client.Y >= 0 && client.Y < height;
        }

        if (index >= 0 && ItemMenuRequested is { } showItemMenu)
        {
            string path = items[index].FullPath;
            selection = index;
            SetFocus(Hwnd);
            Redraw();
            showItemMenu(path, screen.X, screen.Y);
            return true;
        }
        if (header && HeaderMenuRequested is { } showHeaderMenu)
        {
            ClearSelection();
            showHeaderMenu(screen.X, screen.Y);
            return true;
        }
        return false;
    }

    private Point ItemMenuAnchor(int index)
    {
        var cells = Cells();
        int offset = index - (int)(scroll / cells.RowStride) * cells.Columns;
        if (offset < 0 || offset / cells.Columns >= cells.VisibleRows)
            offset = 0;
        var (x, y) = cells.Origin(offset);
        y -= scroll % cells.RowStride;
        return new Point
        {
            X = Math.Clamp((int)((x + cells.Width / 2) * dpi / 96), 0, width - 1),
            Y = Math.Clamp((int)((y + cells.Height / 2) * dpi / 96), 0, height - 1)
        };
    }

    private static Point MousePoint(nint packed) => new()
    {
        X = unchecked((short)(long)packed),
        Y = unchecked((short)((long)packed >> 16))
    };
}
