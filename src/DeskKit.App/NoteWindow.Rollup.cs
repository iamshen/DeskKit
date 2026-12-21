using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint CollapseCommand = 0x1120, EdgeAutoHideCommand = 0x1130;
    private readonly FenceRollup rollup = new() { CollapseDelay = 120 };
    private bool rollupSuspended;

    private void AddRollupMenu()
    {
        nint menu = GetSystemMenu(window, false);
        if (!AppendMenuW(menu, 0, CollapseCommand, "收起便签") ||
            !AppendMenuW(menu, 0, EdgeAutoHideCommand, "贴边自动隐藏"))
            throw new Win32Exception();
        UpdateRollupMenu();
    }

    private void UpdateRollupMenu()
    {
        nint menu = GetSystemMenu(window, false);
        ModifyMenuW(menu, CollapseCommand, 0, CollapseCommand, note.Collapsed ? "展开便签" : "收起便签");
        CheckMenuItem(menu, EdgeAutoHideCommand, note.EdgeAutoHide ? 8u : 0);
    }

    private void ChangeRollup(uint command)
    {
        bool collapsed = command == CollapseCommand ? !note.Collapsed : note.Collapsed;
        bool edge = command == EdgeAutoHideCommand ? !note.EdgeAutoHide : note.EdgeAutoHide;
        if (!store.SetRollup(note.Id, collapsed, edge))
            return;

        bool changedHeight = collapsed != note.Collapsed;
        rollup.Reset(window);
        if (changedHeight && !collapsed)
            SetWindowRgn(window, 0, true);
        note = note with { Collapsed = collapsed, EdgeAutoHide = edge };
        UpdateRollupMenu();
        if (changedHeight)
        {
            Layout();
            ReadPicture();
            SetFocus(collapsed ? HeaderFocus : enlarged ? image : ActiveBody);
        }
        ResumeEdgeHide();
    }

    private void RollUpToHeader()
    {
        ShowWindow(editor, 0);
        if (previewBody != 0) ShowWindow(previewBody, 0);
        ReleaseBodyDrawing();
        ShowWindow(image, 0);
        ShowWindow(previous, 0);
        ShowWindow(next, 0);
        ShowWindow(saveImage, 0);
        if (!GetWindowRect(window, out Rect bounds))
            return;
        CursorPoint top = default;
        if (!ClientToScreen(window, ref top))
            return;
        nint region = CreateRectRgn(0, 0, bounds.Right - bounds.Left, top.Y - bounds.Top + Dip(32));
        if (region != 0 && SetWindowRgn(window, region, true) == 0)
            DeleteObject(region);
    }

    private void SuspendEdgeHide()
    {
        rollupSuspended = true;
        rollup.Reset(window);
    }

    private void ResumeEdgeHide(bool activating = false)
    {
        rollupSuspended = false;
        rollup.EdgeAutoHide = note.EdgeAutoHide && !note.Collapsed;
        if (!rollup.EdgeAutoHide)
            return;
        if (activating || PointerIsOverNote())
            rollup.Enter(window);
        else
            rollup.Leave(window);
    }

    private bool PointerIsOverNote()
    {
        if (!GetCursorPos(out CursorPoint point))
            return false;
        nint actual = WindowFromPoint(point);
        return actual == window || IsChild(window, actual);
    }

    private void TrackEdgePointer(nint target, uint message)
    {
        if (!rollup.EdgeAutoHide || rollupSuspended)
            return;
        switch (message)
        {
            case 0x0200: // WM_MOUSEMOVE
            case 0x00A0: // WM_NCMOUSEMOVE
                // When no input desktop is available, the window message is the available pointer signal.
                if (GetCursorPos(out _))
                {
                    MouseTracking tracking = new()
                    {
                        Size = (uint)sizeof(MouseTracking), Window = target,
                        Flags = message == 0x00A0 ? 0x12u : 2u
                    };
                    TrackMouseEvent(ref tracking);
                }
                rollup.Enter(window);
                break;
            case 0x02A3: // WM_MOUSELEAVE
            case 0x02A2: // WM_NCMOUSELEAVE
                if (!PointerIsOverNote())
                    rollup.Leave(window);
                break;
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct CursorPoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseTracking { public uint Size, Flags; public nint Window; public uint HoverTime; }

    [DllImport("user32")] private static extern bool GetCursorPos(out CursorPoint point);
    [DllImport("user32")] private static extern nint WindowFromPoint(CursorPoint point);
    [DllImport("user32")] private static extern bool IsChild(nint parent, nint child);
    [DllImport("user32")] private static extern bool TrackMouseEvent(ref MouseTracking tracking);
    [DllImport("user32")] private static extern bool ClientToScreen(nint hwnd, ref CursorPoint point);
    [DllImport("user32")] private static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);
    [DllImport("gdi32")] private static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("user32")] private static extern uint CheckMenuItem(nint menu, uint id, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool ModifyMenuW(nint menu, uint item, uint flags, nuint newId, string title);
}
