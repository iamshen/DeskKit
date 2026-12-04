using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    public event Action<string>? FileDragRequested;
    private string? dragFile;
    private int pressX, pressY;

    private void ArmFileDrag(int index, nint point)
    {
        if (FileDragRequested is null || index < 0)
            return;
        SetCapture(Hwnd);
        if (GetCapture() != Hwnd)
            return;
        dragFile = items[index].FullPath;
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
                if (Math.Abs(unchecked((short)point) - pressX) < GetSystemMetricsForDpi(68, dpi) &&
                    Math.Abs(unchecked((short)(point >> 16)) - pressY) < GetSystemMetricsForDpi(69, dpi))
                    return false;
                EndFilePress();
                FileDragRequested?.Invoke(path);
                return true;
            case 0x0215: // WM_CAPTURECHANGED
                dragFile = null;
                break;
            case 0x001F: // WM_CANCELMODE
            case 0x0202: // WM_LBUTTONUP
            case 0x0200: // left button no longer down
            case 0x0100 when keys == 27:
                EndFilePress();
                break;
        }
        return false;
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
