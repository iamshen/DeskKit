using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Notes;
using DeskKit.Host.Rendering;
using DeskKit.Widgets;
using DeskKit.Shell.Desktop;
using Microsoft.Data.Sqlite;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow : IDisposable
{
    private int wheelRemainder;

    [DllImport("user32")]
    private static extern bool SystemParametersInfoW(uint action, uint size, out uint lines, uint flags);

    private void ScrollEditor(short delta)
    {
        wheelRemainder += delta;
        int steps = wheelRemainder / 120;
        wheelRemainder %= 120;
        if (steps == 0) return;
        if (!SystemParametersInfoW(0x68, 0, out uint lines, 0)) lines = 3; // SPI_GETWHEELSCROLLLINES
        if (lines == uint.MaxValue)
        {
            for (int i = 0; i < Math.Abs(steps); i++)
                SendMessageW(editor, 0xB5, steps > 0 ? 2u : 3u, 0); // EM_SCROLL by page
        }
        else if (lines != 0)
            SendMessageW(editor, 0xB6, 0, -(nint)steps * (nint)lines); // EM_LINESCROLL
    }

    private const string WindowClass = "DeskKit.Note";
    private const int BodyId = 302, ImageId = 303, PreviousId = 304, NextId = 305, SaveImageId = 306, ColorPresetId = 307;
    private const int NoteActionsId = 309;
    private const int HeaderNewNoteId = 310, HeaderPinId = 311;
    private const uint NewNoteCommand = 0x1160, AllNotesCommand = 0x1170;
    private const uint VisibleChild = 0x50000000;
    private const uint Paste = 0x0302;
    private const int SaveTimer = 1;
    private readonly NoteStore store;
    private DesktopNote note;
    private readonly string directory;
    private readonly Func<NoteImage?>? previewImage;
    private readonly Action<nint> createNote, showAllNotes;
    private readonly Action closed;
    private NoteHeader? header;
    private WidgetDrawingIdle drawingIdle;
    private readonly List<string> images;
    private readonly nint module = GetModuleHandleW(null);
    private static int windowCount;
    private GCHandle self;
    private nint window, label, editor, image, previous, next, saveImage, colorPreset, noteActions, headerNewNote, headerPin, background, stripe, font;
    private nint HeaderFocus => desktopHosted ? noteActions : colorPreset;
    private uint fontDpi;
    private nint bodyFont, fontSizeMenu;
    private NoteColors colors;
    private bool darkPalette;
    private bool dirty, hasClass, enlarged;
    private bool composing;
    private bool disposed;
    private int imageIndex;
    private NotePicture? picture;
    private PictureSource pictureSource;
    private ShellFileDrop? fileDrop;

    private readonly record struct PictureSource(string Path, long Length, DateTime LastWrite, int Width, int Height, uint Dpi);

    public NoteWindow(DesktopNote note, Rectangle bounds, string directory, NoteStore store,
        Func<NoteImage?>? previewImage, bool desktopHosted, Action<nint> createNote, Action<nint> showAllNotes, Action closed)
    {
        this.directory = directory;
        this.desktopHosted = desktopHosted;
        this.note = note;
        this.store = store;
        this.previewImage = previewImage;
        this.createNote = createNote;
        this.showAllNotes = showAllNotes;
        this.closed = closed;
        images = [.. note.Images];
        imageIndex = Math.Max(0, images.Count - 1);
        try
        {
            if (windowCount == 0)
            {
                fixed (char* name = WindowClass)
                {
                    Class cls = new() { Size = (uint)sizeof(Class), Procedure = &WindowProc, Instance = module,
                        Icon = WindowIcon.Large, SmallIcon = WindowIcon.Small, Name = name, Cursor = LoadCursorW(0, 32512) };
                    if (RegisterClassExW(ref cls) == 0)
                        throw new Win32Exception();
                }
            }
            windowCount++;
            hasClass = true;
            self = GCHandle.Alloc(this);
            const uint layered = 0x00080000, toolWindow = 0x80;
            window = CreateWindowExW(desktopHosted ? layered | toolWindow : layered, WindowClass, string.IsNullOrWhiteSpace(note.Title) ? "便签" : note.Title,
                0x80CC0000, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0, 0, module, GCHandle.ToIntPtr(self));
            if (window == 0)
                throw new Win32Exception();

            if (!desktopHosted) WindowIcon.Apply(window);
            nint menu = GetSystemMenu(window, false);
            if (!AppendMenuW(menu, 0, NewNoteCommand, "新建便签") ||
                !AppendMenuW(menu, 0, AllNotesCommand, "全部便签…") ||
                !AppendMenuW(menu, 0, 0x1100, "移入便签回收站") ||
                !AppendMenuW(menu, 0, OpacityCommand, "便签不透明度…"))
                throw new Win32Exception();
            if (!AppendMenuW(GetSystemMenu(window, false), 0, 0x3100, "导出 Markdown…"))
                throw new Win32Exception();
            if (!AppendMenuW(menu, 0, PreviewBodyCommand, "预览正文\tF4"))
                throw new Win32Exception();
            AddFormatMenu(menu);
            fontSizeMenu = AddFontSizeMenu(menu);

            AddRollupMenu();
            AddLayerMenu();
            AddMonitorMenu();
            label = Child("STATIC", "便签正文", VisibleChild, 301);
            editor = Child("EDIT", note.Markdown, VisibleChild | 0x10044, BodyId); // Tab, multiline, auto-scroll without a visible scrollbar.
            // The accessibility proxy labels standard controls from the preceding static sibling.
            SetWindowPos(editor, label, 0, 0, 0, 0, 0x13);
            image = Child("BUTTON", "查看图片", 0x4001000B, ImageId);
            previous = Child("BUTTON", "上一张", 0x40010000, PreviousId);
            next = Child("BUTTON", "下一张", 0x40010000, NextId);
            saveImage = Child("BUTTON", "另存原图", 0x40010000, SaveImageId);
            colorPreset = Child("BUTTON", "", VisibleChild | 0x10000, ColorPresetId);
            noteActions = Child("BUTTON", "便签菜单", VisibleChild | 0x10000 | (desktopHosted ? 0xBu : 0), NoteActionsId);
            if (desktopHosted)
            {
                headerNewNote = Child("BUTTON", "新建便签", VisibleChild | 0x10000 | 0xB, HeaderNewNoteId);
                headerPin = Child("BUTTON", note.Topmost ? "取消便签置顶" : "便签置顶", VisibleChild | 0x10000 | 0xB, HeaderPinId);
                ActionHint.Attach(headerNewNote);
                ActionHint.Attach(headerPin);
                ActionHint.Attach(noteActions);
                foreach (nint control in new[] { headerNewNote, headerPin })
                    if (!SetWindowSubclass(control, &ControlProc, 1, (nuint)GCHandle.ToIntPtr(self))) throw new Win32Exception();
                ShowWindow(colorPreset, 0);
                SetWindowStyle(GetWindowLongPtrW(window, StyleIndex) & ~0x00C40000);
                if (!SetWindowPos(window, 0, 0, 0, 0, 0, 0x37)) throw new Win32Exception();
            }
            foreach (nint control in new[] { editor, image, previous, next, saveImage, colorPreset, noteActions })
            {
                if (!SetWindowSubclass(control, &ControlProc, 1, (nuint)GCHandle.ToIntPtr(self)))
                    throw new Win32Exception();
            }
            if (desktopHosted && !note.Topmost)
                ApplyLayer(false);
            else
                ApplyOpacity(note.Opacity);
            fileDrop = ShellFileDrop.TryRegister(window, path => NoteStore.IsImageExtension(Path.GetExtension(path)), ImportImages);
            ApplyPalette();
            Layout();
            ReadPicture();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    [DllImport("user32")] private static extern nint GetSystemMenu(nint window, bool revert);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool AppendMenuW(nint menu, uint flags, nuint id, string title);

    private DesktopWidgetVisibility desktopVisibility;
    internal nint WidgetWindow => window;
    public bool HiddenByDesktop => desktopVisibility.IsHidden;

    public void SetDesktopVisible(bool show)
    {
        if (!show && editingInTopLevel)
            RestoreEditedLayer();
        desktopVisibility.Apply(window, show);
    }

    public void Show(bool activate)
    {
        desktopVisibility = default;
        if (activate)
            rollup.Reset(window);
        ShowWindow(window, activate ? 5 : 8);
        if (desktopHosted) RedrawWindow(window, 0, 0, 0x185); // invalidate, erase and synchronously paint the new redirection surface and children
        if (note.Topmost && !SetWindowPos(window, -1, 0, 0, 0, 0, 0x13))
            throw new Win32Exception();
        ResumeEdgeHide(activate);
        if (activate)
        {
            SetForegroundWindow(window);
            SetFocus(note.Collapsed ? HeaderFocus : enlarged ? image : ActiveBody);
            if (note.Opacity == 0)
                ChangeOpacity();
        }
    }

    private nint Child(string type, string title, uint style, int id)
    {
        nint control = CreateWindowExW(0, type, title, style, 0, 0, 0, 0, window, id, module, 0);
        return control != 0 ? control : throw new Win32Exception();
    }

    internal static void Try(nint owner, Action action)
    {
        try { action(); }
        catch (Exception error) when (IsOperationError(error))
        {
            WindowIcon.Message(owner, error.Message, "便签操作失败", 0x10);
        }
    }

    private static bool IsOperationError(Exception error) => error is SqliteException or InvalidDataException or IOException or
        UnauthorizedAccessException or Win32Exception or COMException or InvalidOperationException or ArgumentException;

    public void SaveBounds() => Try(window, SaveCurrentMonitorBounds);

    public bool HasDraft => dirty || composing || !WidgetLiveSync.WindowEnabled(window);

    public bool Matches(DesktopNote incoming) => (incoming with { Images = note.Images }) == note &&
        incoming.Images.SequenceEqual(images);

    private void Flush()
    {
        if (!dirty)
            return;
        KillTimer(window, SaveTimer);
        string body = ReadBody();
        store.Edit(note.Id, note.Title, body);
        note = note with { Markdown = body };
        dirty = false;
    }

    private string ReadBody()
    {
        int length = GetWindowTextLengthW(editor);
        var buffer = new char[length + 1];
        fixed (char* text = buffer)
            length = GetWindowTextW(editor, text, buffer.Length);
        return new string(buffer, 0, length);
    }

    private void ApplyPalette()
    {
        darkPalette = NoteColors.UsesDarkTheme;
        colors = NoteColors.Resolve(note.ColorPreset, darkPalette);
        SetWindowTextW(colorPreset, "切换配色 " + NoteColorPresets.Name(note.ColorPreset, darkPalette));
        if (background != 0) DeleteObject(background);
        if (stripe != 0) DeleteObject(stripe);
        background = CreateSolidBrush(ColorRef(colors.Body));
        stripe = CreateSolidBrush(ColorRef(colors.Header));
        InvalidateRect(window, 0, true);
        InvalidateRect(label, 0, true);
        InvalidateRect(editor, 0, true);
        if (desktopHosted)
        {
            InvalidateRect(headerNewNote, 0, true);
            InvalidateRect(headerPin, 0, true);
            InvalidateRect(noteActions, 0, true);
        }
        if (previewBody != 0) InvalidateRect(previewBody, 0, true);
        InvalidateRect(image, 0, true);
    }

    private static uint ColorRef(uint rgb) => (rgb >> 16) | (rgb & 0xFF00) | ((rgb & 0xFF) << 16);

    private int Dip(int value) => (int)Math.Round(value * GetDpiForWindow(window) / 96d);

    private void Layout()
    {
        uint dpi = GetDpiForWindow(window);
        if (fontDpi != dpi)
        {
            nint previousFont = font;
            font = CreateNoteFont(14);
            SendMessageW(label, 0x30, (nuint)font, 1);
            ApplyBodyFont();
            SendMessageW(previous, 0x30, (nuint)font, 1);
            SendMessageW(saveImage, 0x30, (nuint)font, 1);
            SendMessageW(next, 0x30, (nuint)font, 1);
            SendMessageW(colorPreset, 0x30, (nuint)font, 1);
            SendMessageW(noteActions, 0x30, (nuint)font, 1);
            if (previousFont != 0) DeleteObject(previousFont);
            fontDpi = dpi;
        }
        GetClientRect(window, out Rect bounds);
        int padding = Dip(8), contentTop = Dip(32) + padding;
        int width = Math.Max(1, bounds.Right - 2 * padding), height = Math.Max(1, bounds.Bottom - contentTop - padding);
        int imageHeight = images.Count == 0 ? 0 : enlarged ? height : height / 2;
        int editorHeight = images.Count == 0 ? height : Math.Max(1, height - imageHeight - padding);
        bool navigation = images.Count > 1;
        int buttons = navigation || enlarged ? Dip(28) : 0;
        if (desktopHosted)
        {
            int action = Dip(28);
            MoveWindow(label, 0, 0, 1, 1, true); // native label remains available to the edit's accessibility proxy
            MoveWindow(headerNewNote, Dip(4), Dip(2), action, action, true);
            MoveWindow(headerPin, Math.Max(0, bounds.Right - 2 * action - Dip(4)), Dip(2), action, action, true);
            MoveWindow(noteActions, Math.Max(0, bounds.Right - action - Dip(4)), Dip(2), action, action, true);
        }
        else
        {
            int colorWidth = Math.Min(Math.Max(1, width / 2), Dip(128));
            int actionsWidth = Math.Min(Math.Max(1, width / 3), Dip(72));
            MoveWindow(label, Dip(10), Dip(6), Math.Max(1, width - colorWidth - actionsWidth - 2 * padding), Dip(20), true);
            MoveWindow(colorPreset, bounds.Right - 2 * padding - actionsWidth - colorWidth, Dip(3), colorWidth, Dip(26), true);
            MoveWindow(noteActions, bounds.Right - padding - actionsWidth, Dip(3), actionsWidth, Dip(26), true);
        }
        if (note.Collapsed)
        {
            RollUpToHeader();
            return;
        }
        LayoutBody(padding, contentTop, width, editorHeight);
        if (imageHeight > 0)
        {
            int imageTop = enlarged ? contentTop : contentTop + editorHeight + padding;
            MoveWindow(image, padding, imageTop, width, Math.Max(1, imageHeight - buttons), true);
            int buttonWidth = Math.Min(Dip(74), Math.Max(1, (width - Dip(8)) / (navigation && enlarged ? 3 : 2)));
            MoveWindow(saveImage, padding + width - buttonWidth, imageTop + imageHeight - buttons, buttonWidth, buttons, true);
            ShowWindow(saveImage, enlarged ? 8 : 0);
            MoveWindow(previous, padding, imageTop + imageHeight - buttons, buttonWidth, buttons, true);
            MoveWindow(next, padding + buttonWidth + Dip(4), imageTop + imageHeight - buttons, buttonWidth, buttons, true);
            ShowWindow(image, 8);
            ShowWindow(previous, navigation ? 8 : 0);
            ShowWindow(next, navigation ? 8 : 0);
        }
    }

    private void ReadPicture()
    {
        try
        {
            if (CurrentPictureSource() is not { } source)
            {
                StopPicture();
                picture = null;
                return;
            }
            if ((picture is null || pictureSource != source) && pictureRequest?.Source != source)
            {
                StopPicture();
                picture = null;
                StartPicture(source);
            }
        }
        catch (Exception error) when (IsOperationError(error))
        {
            StopPicture();
            picture = null;
        }

        UpdatePictureCaption();
    }

    private string OriginalPath(string relative)
    {
        string name = Path.GetFileName(relative);
        if (name.Length == 0 || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            relative.Replace('\\', '/') != "images/" + name)
            throw new InvalidDataException("便签图片路径无效。");
        return Path.Combine(directory, "images", name);
    }

    private bool ImportImages(IReadOnlyList<string> paths)
    {
        int before = images.Count;
        Try(window, () =>
        {
            foreach (string path in paths)
            {
                using var original = File.OpenRead(path);
                images.Add(store.AttachImage(note.Id, original, Path.GetExtension(path)));
            }
        });
        if (images.Count == before) return false;
        imageIndex = images.Count - 1;
        Layout();
        ReadPicture();
        return true;
    }

    private bool Attach()
    {
        bool handled = false;
        Try(window, () =>
        {
            string relative;
            using (NoteImage? original = previewImage is null ? NoteClipboard.Read(window) : previewImage())
            {
                if (original is null)
                    return;
                handled = true;
                relative = store.AttachImage(note.Id, original.Stream, original.Extension, original.Dispose);
            }
            images.Add(relative);
            imageIndex = images.Count - 1;
            Layout();
            if (ActiveBody == editor) SendMessageW(editor, 0xB7, 0, 0); // Pasting an image shrinks the editor.
            ReadPicture();
        });
        return handled;
    }

    private void Command(int id)
    {
        switch (id)
        {
            case HeaderNewNoteId: createNote(window); break;
            case HeaderPinId: Try(window, ChangeLayer); break;
            case NoteActionsId:
                Try(window, ShowNoteActions);
                break;
            case SaveImageId when enlarged && images.Count > 0:
                Try(window, () => NoteExport.SaveImage(window, OriginalPath(images[imageIndex])));
                break;
            case ColorPresetId:
                Try(window, () => SetPalette(NoteColorPresets.Next(note.ColorPreset)));
                break;
            case ImageId:
                enlarged = !enlarged;
                Layout();
                ReadPicture();
                SetFocus(note.Collapsed ? HeaderFocus : enlarged ? image : ActiveBody);
                break;
            case PreviousId when images.Count > 1:
            case NextId when images.Count > 1:
                imageIndex = (imageIndex + images.Count + (id == NextId ? 1 : -1)) % images.Count;
                ReadPicture();
                break;
        }
    }

    private void PaintInterior(nint dc)
    {
        GetClientRect(window, out var bounds);
        FillRect(dc, in bounds, background);
        drawingIdle.Mark(window);
        try { (header ??= new()).Draw(dc, bounds.Right, Math.Min(bounds.Bottom, Dip(32)), GetDpiForWindow(window), colors.Header); }
        catch (Exception error) when (error is COMException or Win32Exception)
        {
            bounds.Bottom = Math.Min(bounds.Bottom, Dip(32));
            FillRect(dc, in bounds, stripe);
        }
    }

    private void ReleaseWidgetDrawing()
    {
        header?.Dispose();
        header = null;
        ReleaseBodyDrawing();
    }

    private void DrawImage(in DrawItem item)
    {
        Rect rect = item.Bounds;
        FillRect(item.Dc, in rect, background);
        if (picture is { } bitmap)
        {
            BitmapInfo info = new() { Size = (uint)sizeof(BitmapInfo), Width = bitmap.Width,
                Height = -bitmap.Height, Planes = 1, Bits = 32 };
            fixed (byte* data = bitmap.Bgra)
                StretchDIBits(item.Dc, (rect.Right - bitmap.Width) / 2, (rect.Bottom - bitmap.Height) / 2,
                    bitmap.Width, bitmap.Height, 0, 0, bitmap.Width, bitmap.Height, data, in info, 0, 0xCC0020);
        }
        else
        {
            SetTextColor(item.Dc, ColorRef(colors.Text));
            SetBkMode(item.Dc, 1);
            DrawTextW(item.Dc, pictureRequest is null ? "图片不可用" : "正在读取图片…", -1, ref rect, 0x25);
        }
        if ((item.State & 0x10) != 0)
            DrawFocusRect(item.Dc, in rect);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        StopPicture();
        fileDrop?.Dispose();
        if (window != 0)
        {
            if (embedded)
                DeskKit.Host.Desktop.DesktopManager.DetachDesktopWindow(window);
            rollup.Reset(window);
            Try(window, Flush);
            DestroyWindow(window);
            window = 0;
        }
        ReleaseWidgetDrawing();
        if (bodyFont != 0) DeleteObject(bodyFont);
        if (font != 0) DeleteObject(font);
        if (background != 0) DeleteObject(background);
        if (stripe != 0) DeleteObject(stripe);
        if (self.IsAllocated) self.Free();
        if (hasClass && --windowCount == 0) UnregisterClassW(WindowClass, module);
        closed();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WindowProc(nint hwnd, uint message, nuint wp, nint lp)
    {
        if (message == 0x81) // WM_NCCREATE, first field of CREATESTRUCT is lpCreateParams.
            SetWindowLongPtrW(hwnd, -21, *(nint*)lp);
        nint state = GetWindowLongPtrW(hwnd, -21);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not NoteWindow { editor: not 0 } note)
            return DefWindowProcW(hwnd, message, wp, lp);
        switch (message)
        {
            case 0x112 when (wp & 0xfff0) is BoldCommand or ItalicCommand or StrikeCommand or
                BulletCommand or NumberCommand or ChecklistCommand or ToggleCheckCommand:
                Try(hwnd, () => note.ApplyFormat((uint)wp & 0xfff0));
                return 0;
            case 0x112 when (wp & 0xfff0) == NewNoteCommand:
                note.createNote(hwnd);
                return 0;
            case 0x112 when (wp & 0xfff0) == AllNotesCommand:
                Try(hwnd, () => { note.Flush(); note.showAllNotes(hwnd); });
                return 0;
            case 0x112 when (wp & 0xfff0) is >= FirstPaletteCommand and <= LastPaletteCommand:
                Try(hwnd, () => note.SetPalette(MenuPalettes[(int)((wp & 0xfff0) - FirstPaletteCommand) / 16]));
                return 0;
            case 0x112 when (wp & 0xfff0) == PreviewBodyCommand:
                Try(hwnd, () => note.SetBodyPreview(note.bodyMarkup is null));
                return 0;
            case 0x112 when (wp & 0xfff0) is >= ForegroundDefaultCommand and <= LastForegroundCommand:
                Try(hwnd, () => note.ApplyForeground((uint)wp & 0xfff0));
                return 0;
            case 0x112 when (wp & 0xfff0) == HighlightCommand:
                Try(hwnd, note.ToggleHighlight);
                return 0;
            case 0x112 when (wp & 0xfff0) is CollapseCommand or EdgeAutoHideCommand:
                Try(hwnd, () => note.ChangeRollup((uint)wp & 0xfff0));
                return 0;
            case 0x112 when (wp & 0xfff0) == MonitorCommand:
                note.ChangeMonitor();
                return 0;
            case 0x112 when (wp & 0xfff0) == LayerCommand:
                Try(hwnd, note.ChangeLayer);
                return 0;
            case 0x112 when (wp & 0xfff0) == OpacityCommand:
                note.ChangeOpacity();
                return 0;
            case 0x112 when (wp & 0xfff0) is >= FirstFontSize and <= LastFontSize:
                Try(hwnd, () => note.SetFontSize(NoteFontSizes.Minimum + ((int)(wp & 0xfff0) - FirstFontSize) / 16));
                return 0;
            case 0x112 when (wp & 0xfff0) == 0x3100:
                Try(hwnd, () => NoteExport.SaveMarkdown(hwnd, note.directory, note.ReadBody(), note.images.Select(note.OriginalPath).ToArray()));
                return 0;
            case 0x112 when (wp & 0xfff0) == 0x1100:
                Try(hwnd, () =>
                {
                    note.Flush();
                    if (note.store.SetDeleted(note.note.Id, true))
                        note.Dispose();
                });
                return 0;
            case PictureReadyMessage:
                note.CompletePicture(wp);
                return 0;
            case 0x10: // WM_CLOSE
                note.Dispose();
                return 0;
            case 5: // WM_SIZE
                note.Layout();
                break;
            case 0x007E when !note.desktopHosted && note.HasPinnedMonitor: // WM_DISPLAYCHANGE in preview.
                Try(hwnd, () => note.RestorePinnedMonitor(FenceMonitors.Read()));
                break;
            case 0x02E0 when note.placingMonitor: // The selected display already supplies the final geometry.
                return 0;
            case 0x02E0: // WM_DPICHANGED
                Rect proposed = *(Rect*)lp;
                SetWindowPos(hwnd, 0, proposed.Left, proposed.Top, proposed.Right - proposed.Left, proposed.Bottom - proposed.Top, 0x14);
                note.Layout();
                note.ReadPicture();
                return 0;
            case 0x211: // WM_ENTERMENULOOP
            case 0x231: // WM_ENTERSIZEMOVE
                note.SuspendEdgeHide();
                break;
            case 0x212: // WM_EXITMENULOOP
                note.ResumeEdgeHide();
                break;
            case 0x0006 when (wp & 0xffff) == 0: // WM_ACTIVATE, WA_INACTIVE
                if (!note.rollupSuspended && !note.PointerIsOverNote())
                    note.rollup.Leave(hwnd);
                break;
            case 0x113 when wp == RestoreEditedLayerTimer:
                if (note.ShouldRestoreEditedLayer())
                    Try(hwnd, note.RestoreEditedLayer);
                return 0;
            case 0x0200: // WM_MOUSEMOVE
            case 0x00A0: // WM_NCMOUSEMOVE
            case 0x02A3: // WM_MOUSELEAVE
            case 0x02A2: // WM_NCMOUSELEAVE
                note.TrackEdgePointer(hwnd, message);
                break;
            case 0x00A5 when note.desktopHosted && wp == 2: // WM_NCRBUTTONUP, HTCAPTION
                Try(hwnd, () => note.ShowWidgetMenu(lp));
                return 0;
            case 0x0084 when note.rollup.IsClipped: // WM_NCHITTEST
                return 1; // Let the strip receive hover without becoming a resize handle.
            case 0x0084 when note.desktopHosted:
                return note.DesktopHit(lp);
            case 0x232: // WM_EXITSIZEMOVE
                if (note.editingInTopLevel)
                    GetWindowRect(hwnd, out note.editingBounds);
                note.rollup.Reset(hwnd);
                note.ResumeEdgeHide();
                note.SaveBounds();
                note.ReadPicture();
                return 0;
            case 0x111: // WM_COMMAND
                if (lp == note.editor && (wp >> 16) == 0x300) // EN_CHANGE
                {
                    note.dirty = true;
                    SetTimer(hwnd, SaveTimer, 300, 0);
                }
                else if (lp != 0 && (wp >> 16) == 0)
                    note.Command((int)wp & 0xffff);
                return 0;
            case 0x113 when wp == WidgetDrawingIdle.Timer:
                if (note.drawingIdle.ShouldRelease(hwnd))
                    note.ReleaseWidgetDrawing();
                return 0;
            case 0x113 when wp == SaveTimer:
                Try(hwnd, note.Flush);
                return 0;
            case 0x113 when note.rollup.Tick(hwnd, wp): // WM_TIMER
                return 0;
            case 0x15:
            case 0x1A:
                note.ApplyPalette();
                break;
            case 0x133: // WM_CTLCOLOREDIT
            case 0x138: // WM_CTLCOLORSTATIC
                uint backdrop = lp == note.label ? note.colors.Header : note.colors.Body;
                SetTextColor((nint)wp, ColorRef(note.colors.Text));
                SetBkColor((nint)wp, ColorRef(backdrop));
                return lp == note.label ? note.stripe : note.background;
            case 0xF: // WM_PAINT
                nint dc = BeginPaint(hwnd, out Paint paint);
                try { note.PaintInterior(dc); }
                finally { EndPaint(hwnd, in paint); }
                return 0;
            case 0x318: // WM_PRINTCLIENT
                note.PaintInterior((nint)wp);
                return 0;
            case 0x14: // WM_ERASEBKGND
                return 1;
            case 0x2B when wp == ImageId: // WM_DRAWITEM
                note.DrawImage(in *(DrawItem*)lp);
                return 1;
            case 0x2B when note.desktopHosted && wp is HeaderNewNoteId or HeaderPinId or NoteActionsId:
                note.DrawHeaderAction((int)wp, in *(DrawItem*)lp);
                return 1;
        }
        return DefWindowProcW(hwnd, message, wp, lp);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ControlProc(nint hwnd, uint message, nuint wp, nint lp, nuint id, nuint reference)
    {
        var note = (NoteWindow)GCHandle.FromIntPtr((nint)reference).Target!;
        if (hwnd == note.editor && message == 0x20A) // EDIT without WS_VSCROLL ignores the wheel.
        {
            note.ScrollEditor(unchecked((short)(wp >> 16)));
            return 0;
        }
        if (hwnd == note.editor && message is 0x010D or 0x010E)
            note.composing = message == 0x010D; // WM_IME_STARTCOMPOSITION / WM_IME_ENDCOMPOSITION.
        if (note.desktopHosted && ((message == 0x104 && wp == 32) ||
            (message == 0x7B && (lp == -1 && note.embedded || hwnd == note.colorPreset))))
        {
            Try(note.window, () => note.ShowWidgetMenu(lp == -1 || message == 0x104 ? -1 : lp));
            return 0;
        }
        if (message is 0x0200 or 0x02A3)
            note.TrackEdgePointer(hwnd, message);
        if (message == 0x100 && wp == 0x73 && (lp & 0x40000000) == 0) // F4
        {
            Try(note.window, () => note.SetBodyPreview(note.bodyMarkup is null));
            return 0;
        }
        if (message == 0x100 && wp == 9)
        {
            Span<nint> order = stackalloc nint[7];
            int count = 0;
            if (note.desktopHosted)
            {
                order[count++] = note.headerNewNote;
                order[count++] = note.headerPin;
            }
            else order[count++] = note.colorPreset;
            order[count++] = note.noteActions;
            if (!note.note.Collapsed)
            {
                if (!note.enlarged) order[count++] = note.ActiveBody;
                if (note.images.Count > 0) order[count++] = note.image;
                if (note.images.Count > 1)
                {
                    order[count++] = note.previous;
                    order[count++] = note.next;
                }
                if (note.enlarged && note.images.Count > 0) order[count++] = note.saveImage;
            }
            int current = order[..count].IndexOf(hwnd);
            SetFocus(order[(current + count + (GetKeyState(0x10) < 0 ? -1 : 1)) % count]);
            return 0;
        }
        if (message == 0x102 && wp == 9)
            return 0;
        if ((hwnd == note.editor || hwnd == note.previewBody) &&
            (message == Paste || (message == 0x102 && wp == 0x16)) && note.Attach())
            return 0;
        if (note.HandleBodyPreview(hwnd, message, wp, lp))
            return 0;
        nint result = DefSubclassProc(hwnd, message, wp, lp);
        // Recheck on release because Explorer may finish switching its active window during the press.
        if (message is 0x201 or 0x202 && note.embedded && hwnd == note.editor && GetFocus() != hwnd)
            SetFocus(hwnd);
        if (message == 0x202 && hwnd == note.editor && note.embedded)
            Try(note.window, note.BeginTopLevelEdit);
        return result;
    }
}
