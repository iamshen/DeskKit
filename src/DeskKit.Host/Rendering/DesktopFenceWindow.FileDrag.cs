using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    public event Action<string>? FileDragRequested;
    public event Action<IReadOnlyList<string>>? ManualOrderCommitted;
    private string? dragFile;
    private int pressX, pressY;
    private bool fileDragStarted;

    private void ArmFileDrag(int index, nint point)
    {
        if ((FileDragRequested is null && ManualOrderCommitted is null) || index < 0)
            return;
        SetCapture(Hwnd);
        if (GetCapture() != Hwnd)
            return;
        dragFile = items[index].FullPath;
        fileDragStarted = false;
        pressX = unchecked((short)point);
        pressY = unchecked((short)(point >> 16));
    }

    private bool HandleFileDrag(uint message, nuint keys, nint point)
    {
        if (dragFile is not { } path)
            return false;
        switch (message)
        {
            case 0x0200 when (keys & 1) != 0:
                Point pointer = MousePoint(point);
                if (!fileDragStarted && Math.Abs(pointer.X - pressX) < GetSystemMetricsForDpi(68, dpi) &&
                    Math.Abs(pointer.Y - pressY) < GetSystemMetricsForDpi(69, dpi))
                    return false;
                fileDragStarted = true;
                if (ManualOrderCommitted is not null &&
                    (uint)pointer.X < (uint)width && (uint)pointer.Y < (uint)height)
                    return false;
                EndFilePress();
                FileDragRequested?.Invoke(path);
                return true;
            case 0x0202: // WM_LBUTTONUP
                bool reorder = fileDragStarted && ManualOrderCommitted is not null;
                EndFilePress();
                if (reorder)
                    CommitManualOrder(path, FileSlot(MousePoint(point), allowGap: true));
                return reorder;
            case 0x0215: // WM_CAPTURECHANGED
                dragFile = null;
                break;
            case 0x001F: // WM_CANCELMODE
            case 0x0200: // left button no longer down
            case 0x0100 when keys == 27:
                EndFilePress();
                break;
        }
        return false;
    }

    private void CommitManualOrder(string path, int slot)
    {
        if (slot < 0 || items.Count < 2)
            return;
        var order = items.Select(item => item.FullPath).ToList();
        int source = order.FindIndex(item => StringComparer.OrdinalIgnoreCase.Equals(item, path));
        int target = Math.Min(slot, order.Count - 1);
        if (source < 0 || source == target)
            return;
        order.RemoveAt(source);
        order.Insert(target, path);
        if (items.Count != allItems.Count)
        {
            var visiblePaths = order.ToHashSet(StringComparer.OrdinalIgnoreCase);
            int next = 0;
            order = allItems.Select(item => visiblePaths.Contains(item.FullPath) ? order[next++] : item.FullPath).ToList();
        }
        ManualOrderCommitted?.Invoke(order);
    }

    private void EndFilePress()
    {
        dragFile = null;
        if (GetCapture() == Hwnd)
            ReleaseCapture();
    }

    [DllImport("user32")] private static extern nint SetCapture(nint hwnd);
    [DllImport("user32")] private static extern nint GetCapture();
    [DllImport("user32")] private static extern bool ReleaseCapture();
    [DllImport("user32")] private static extern int GetSystemMetricsForDpi(int metric, uint dpi);
}
