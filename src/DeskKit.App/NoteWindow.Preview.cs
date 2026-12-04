using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Core.Notes;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint PreviewBodyCommand = 0x3300;
    private const int PreviewBodyId = 308;
    private nint previewBody;
    private NoteMarkup? bodyMarkup;
    private NoteBody? bodyDrawing;
    private int previewOffset, previewLimit;
    private nint ActiveBody => bodyMarkup is null ? editor : previewBody;

    private void SetBodyPreview(bool enabled)
    {
        if ((enabled && note.Collapsed) || enabled == (bodyMarkup is not null))
            return;
        if (enlarged)
            Command(ImageId);
        if (enabled)
        {
            if (previewBody == 0)
            {
                previewBody = Child("STATIC", "", 0x40210100, PreviewBodyId); // Child, vertical scrollbar, Tab, SS_NOTIFY.
                if (!SetWindowSubclass(previewBody, &ControlProc, 1, (nuint)GCHandle.ToIntPtr(self)))
                {
                    DestroyWindow(previewBody);
                    previewBody = 0;
                    throw new Win32Exception();
                }
            }
            bodyMarkup = NoteMarkdown.Render(ReadBody());
            SetWindowTextW(previewBody, bodyMarkup.Text);
            previewOffset = previewLimit = 0;
        }
        else
        {
            bodyMarkup = null;
            SetWindowTextW(previewBody, string.Empty);
        }
        CheckMenuItem(GetSystemMenu(window, false), PreviewBodyCommand, enabled ? 8u : 0u);
        Layout();
        SetFocus(note.Collapsed ? colorPreset : ActiveBody);
    }

    private void LayoutBody(int x, int y, int width, int height)
    {
        nint visible = ActiveBody;
        MoveWindow(visible, x, y, width, height, true);
        ShowWindow(editor, !enlarged && visible == editor ? 8 : 0);
        if (previewBody == 0)
            return;
        bool show = !enlarged && visible == previewBody;
        ShowWindow(previewBody, show ? 8 : 0);
        if (!show)
            ReleaseBodyDrawing();
    }

    private void ReleaseBodyDrawing()
    {
        bodyDrawing?.Dispose();
        bodyDrawing = null;
    }

    private void PaintBody(nint dc)
    {
        if (bodyMarkup is null || !GetClientRect(previewBody, out Rect bounds))
            return;
        try
        {
            drawingIdle.Mark(window);
            var (contentHeight, offset) = (bodyDrawing ??= new()).Draw(dc, bounds.Right, bounds.Bottom, GetDpiForWindow(window),
                colors, bodyMarkup, Math.Clamp(note.FontSize, NoteFontSizes.Minimum, NoteFontSizes.Maximum), previewOffset, darkPalette);
            previewOffset = offset;
            previewLimit = Math.Max(0, contentHeight - bounds.Bottom);
            ScrollInfo info = new() { Size = (uint)sizeof(ScrollInfo), Mask = 0xF, Maximum = Math.Max(0, contentHeight - 1),
                Page = (uint)bounds.Bottom, Position = offset };
            SetScrollInfo(previewBody, 1, in info, true); // SB_VERT
        }
        catch (Exception error) when (error is COMException or Win32Exception or ArgumentException)
        {
            System.Diagnostics.Debug.WriteLine(error);
            FillRect(dc, in bounds, background);
            SetTextColor(dc, ColorRef(colors.Text));
            SetBkMode(dc, 1);
            DrawTextW(dc, bodyMarkup.Text, -1, ref bounds, 0x810);
        }
        if (GetFocus() == previewBody)
            DrawFocusRect(dc, in bounds);
    }

    private bool HandleBodyPreview(nint hwnd, uint message, nuint value)
    {
        if (hwnd != previewBody)
            return false;
        switch (message)
        {
            case 0xF: // WM_PAINT
                nint dc = BeginPaint(hwnd, out Paint paint);
                try { PaintBody(dc); }
                finally { EndPaint(hwnd, in paint); }
                return true;
            case 0x318: // WM_PRINTCLIENT
                PaintBody((nint)value);
                return true;
            case 0x14: // WM_ERASEBKGND
                return true;
            case 0x201: // WM_LBUTTONDOWN
                SetFocus(hwnd);
                return true;
            case 0x7: // WM_SETFOCUS
            case 0x8: // WM_KILLFOCUS
                InvalidateRect(hwnd, 0, false);
                return false;
            case 0x20A: // WM_MOUSEWHEEL
                ScrollPreview(previewOffset - (short)(value >> 16) * Dip(note.FontSize) * 3 / 120);
                return true;
            case 0x115: // WM_VSCROLL
                PreviewScrollCommand((ushort)value);
                return true;
            case 0x100:
                int command = value switch
                {
                    0x26 => 0, 0x28 => 1, 0x21 => 2, 0x22 => 3, 0x24 => 6, 0x23 => 7,
                    _ => -1
                };
                if (command < 0) return false;
                PreviewScrollCommand(command);
                return true;
            default:
                return false;
        }
    }

    private void PreviewScrollCommand(int command)
    {
        GetClientRect(previewBody, out Rect bounds);
        int line = Dip(note.FontSize);
        int page = Math.Max(line, bounds.Bottom - line);
        ScrollPreview(command switch
        {
            0 => previewOffset - line,
            1 => previewOffset + line,
            2 => previewOffset - page,
            3 => previewOffset + page,
            4 or 5 => ScrollThumb(),
            6 => 0,
            7 => previewLimit,
            _ => previewOffset
        });
    }

    private int ScrollThumb()
    {
        ScrollInfo info = new() { Size = (uint)sizeof(ScrollInfo), Mask = 0x10 };
        return GetScrollInfo(previewBody, 1, ref info) ? info.Track : previewOffset;
    }

    private void ScrollPreview(int offset)
    {
        int next = Math.Clamp(offset, 0, previewLimit);
        if (next == previewOffset) return;
        previewOffset = next;
        InvalidateRect(previewBody, 0, false);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScrollInfo
    {
        public uint Size, Mask;
        public int Minimum, Maximum;
        public uint Page;
        public int Position, Track;
    }

    [DllImport("user32")] private static extern int SetScrollInfo(nint window, int bar, in ScrollInfo information, bool redraw);
    [DllImport("user32")] private static extern bool GetScrollInfo(nint window, int bar, ref ScrollInfo information);
    [DllImport("user32")] private static extern nint GetFocus();
}
