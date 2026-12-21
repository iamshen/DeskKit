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
    private readonly List<NoteChecklistBounds> checklistBounds = [];
    private int currentCheck, pressedCheck = -1;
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
            currentCheck = 0;
        }
        else
        {
            bodyMarkup = null;
            checklistBounds.Clear();
            pressedCheck = -1;
            SetWindowTextW(previewBody, string.Empty);
        }
        CheckMenuItem(GetSystemMenu(window, false), PreviewBodyCommand, enabled ? 8u : 0u);
        Layout();
        SetFocus(note.Collapsed ? HeaderFocus : ActiveBody);
    }

    private void LayoutBody(int x, int y, int width, int height)
    {
        checklistBounds.Clear();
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
        checklistBounds.Clear();
        try
        {
            drawingIdle.Mark(window);
            var (contentHeight, offset) = (bodyDrawing ??= new()).Draw(dc, bounds.Right, bounds.Bottom, GetDpiForWindow(window),
                colors, bodyMarkup, Math.Clamp(note.FontSize, NoteFontSizes.Minimum, NoteFontSizes.Maximum), previewOffset,
                darkPalette, checklistBounds);
            previewOffset = offset;
            previewLimit = Math.Max(0, contentHeight - bounds.Bottom);
            ScrollInfo info = new() { Size = (uint)sizeof(ScrollInfo), Mask = 0xF, Maximum = Math.Max(0, contentHeight - 1),
                Page = (uint)bounds.Bottom, Position = offset };
            SetScrollInfo(previewBody, 1, in info, true); // SB_VERT
        }
        catch (Exception error) when (error is COMException or Win32Exception or ArgumentException)
        {
            checklistBounds.Clear();
            System.Diagnostics.Debug.WriteLine(error);
            FillRect(dc, in bounds, background);
            SetTextColor(dc, ColorRef(colors.Text));
            SetBkMode(dc, 1);
            DrawTextW(dc, bodyMarkup.Text, -1, ref bounds, 0x810);
        }
        if (GetFocus() != previewBody)
            return;
        if (currentCheck < checklistBounds.Count)
        {
            NoteChecklistBounds check = checklistBounds[currentCheck];
            if (check != default)
                bounds = new() { Left = check.Left, Top = Math.Max(0, check.Top - previewOffset), Right = check.Right,
                    Bottom = Math.Min(bounds.Bottom, check.Bottom - previewOffset) };
            if (bounds.Top >= bounds.Bottom)
                return;
        }
        DrawFocusRect(dc, in bounds);
    }

    private bool HandleBodyPreview(nint hwnd, uint message, nuint value, nint point)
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
                pressedCheck = HitChecklist(point);
                return true;
            case 0x202: // WM_LBUTTONUP
                int hit = HitChecklist(point);
                if (hit >= 0 && pressedCheck == hit)
                {
                    currentCheck = hit;
                    Try(window, TogglePreviewCheck);
                }
                pressedCheck = -1;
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
            case 0x100: // WM_KEYDOWN
                if (bodyMarkup?.Checklist.Count > 0)
                {
                    if (value == 0x20)
                    {
                        if ((point & 0x40000000) == 0)
                            Try(window, TogglePreviewCheck);
                        return true;
                    }
                    if (value is 0x26 or 0x28 && MovePreviewCheck(value == 0x26 ? -1 : 1))
                        return true;
                }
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

    private int HitChecklist(nint point)
    {
        int x = (short)point;
        int y = (short)(point >> 16);
        if (!GetClientRect(previewBody, out Rect bounds) || x < 0 || x >= bounds.Right || y < 0 || y >= bounds.Bottom)
            return -1;
        y += previewOffset;
        for (int index = 0; index < checklistBounds.Count; index++)
        {
            NoteChecklistBounds item = checklistBounds[index];
            if (x >= item.Left && x < item.Right && y >= item.Top && y < item.Bottom)
                return index;
        }
        return -1;
    }

    private bool MovePreviewCheck(int step)
    {
        int next = currentCheck + step;
        if (next < 0 || next >= checklistBounds.Count)
            return false;
        currentCheck = next;
        RevealPreviewCheck();
        InvalidateRect(previewBody, 0, false);
        return true;
    }

    private void RevealPreviewCheck()
    {
        if (currentCheck >= checklistBounds.Count || !GetClientRect(previewBody, out Rect bounds))
            return;
        NoteChecklistBounds item = checklistBounds[currentCheck];
        if (item == default)
            return;
        if (item.Top < previewOffset)
            ScrollPreview(item.Top);
        else if (item.Bottom > previewOffset + bounds.Bottom)
            ScrollPreview(item.Bottom - bounds.Bottom);
    }

    private void TogglePreviewCheck()
    {
        if (bodyMarkup is null || currentCheck >= bodyMarkup.Checklist.Count)
            return;
        int position = bodyMarkup.Checklist[currentCheck].SourcePosition;
        string source = ReadBody();
        if (position >= source.Length || source[position] is not (' ' or 'x' or 'X'))
            return;
        RevealPreviewCheck();
        int start = 0, end = 0;
        SendMessageW(editor, 0xb0, (nuint)(&start), (nint)(&end)); // EM_GETSEL
        SendMessageW(editor, 0xb1, (nuint)position, position + 1); // EM_SETSEL
        char* replacement = stackalloc char[2] { source[position] == ' ' ? 'x' : ' ', '\0' };
        SendMessageW(editor, 0xc2, 1, (nint)replacement); // EM_REPLACESEL, retain undo and EN_CHANGE
        SendMessageW(editor, 0xb1, (nuint)start, end);
        bodyMarkup = NoteMarkdown.Render(ReadBody());
        SetWindowTextW(previewBody, bodyMarkup.Text);
        InvalidateRect(previewBody, 0, false);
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
