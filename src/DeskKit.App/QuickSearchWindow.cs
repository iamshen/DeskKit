using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;
using DeskKit.Search;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.App;

internal sealed class QuickSearchSession(string dataDirectory, TodoPanelSession todos, NoteSession notes) : IDisposable
{
    private QuickSearchWindow? window;

    public void Show(nint owner)
    {
        try
        {
            window ??= new QuickSearchWindow(owner, dataDirectory, Open, () => window = null);
            window.Show();
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            StartupDialog.ShowSearchError(owner, error.Message);
        }
    }

    public void Dispose() => window?.Dispose();

    private void Open(nint owner, SearchResult result)
    {
        if (result.Category == SearchCategory.Notes)
            notes.Open(owner, result.Id);
        else
            todos.ShowItem(owner, result.Id);
    }
}

internal sealed unsafe partial class QuickSearchWindow : IDisposable
{
    private const int LabelId = 201, InputId = 202, CategoryId = 203, StatusId = 204, ResultsId = 205;
    private const uint WmClose = 0x10, WmDrawItem = 0x2B, WmInitDialog = 0x110, WmCommand = 0x111, WmTimer = 0x113;
    private const uint WmActivate = 0x06, WmEraseBackground = 0x14, WmEditColor = 0x133, WmListColor = 0x134;
    private const uint WmDpiChanged = 0x02E0, WmAccept = 0x8064;
    private const uint LbAddString = 0x180, LbResetContent = 0x184, LbSetCurSel = 0x186, LbGetCurSel = 0x188, LbSetItemHeight = 0x1A0;
    private const int QueryLimit = 256;
    private readonly nint owner;
    private readonly Action<nint, SearchResult> open;
    private readonly Action closed;
    private readonly QuickSearchRenderer renderer = new();
    private readonly CancellationTokenSource stopping = new();
    private IReadOnlyList<SearchResult> results = [];
    private SearchCategory category;
    private Task<QuickSearchIndex>? building;
    private QuickSearchIndex? search;
    private GCHandle self;
    private nint hwnd, input, list, label, grouping, status, background, inputBackground, font;
    private bool active;
    private bool composing;

    public QuickSearchWindow(nint owner, string dataDirectory, Action<nint, SearchResult> open, Action closed)
    {
        this.owner = owner;
        this.open = open;
        this.closed = closed;
        self = GCHandle.Alloc(this);
        try
        {
            fixed (byte* template = DialogTemplate())
                hwnd = CreateDialogIndirectParamW(GetModuleHandleW(null), template, owner, &DialogProc, GCHandle.ToIntPtr(self));
            if (hwnd == 0)
                throw new Win32Exception();
            label = GetDlgItem(hwnd, LabelId);
            input = GetDlgItem(hwnd, InputId);
            grouping = GetDlgItem(hwnd, CategoryId);
            status = GetDlgItem(hwnd, StatusId);
            list = GetDlgItem(hwnd, ResultsId);
            background = CreateSolidBrush(renderer.Background);
            inputBackground = CreateSolidBrush(renderer.InputBackground);
            nint state = GCHandle.ToIntPtr(self);
            if (background == 0 || inputBackground == 0 || !SetWindowSubclass(input, &KeyboardProc, 1, state) ||
                !SetWindowSubclass(list, &KeyboardProc, 1, state))
                throw new Win32Exception();
            SendMessageW(input, 0x00C5, QueryLimit, 0); // EM_SETLIMITTEXT
            Place();
            if (SetTimer(hwnd, 1, 25, 0) == 0)
                throw new Win32Exception();
            CancellationToken token = stopping.Token;
            building = Task.Run(() => new QuickSearchIndex(WidgetSearchSource.Read(dataDirectory).Select(document =>
                new SearchDocument(document.IsNote ? SearchCategory.Notes : SearchCategory.Todos, document.Id, document.Title, document.Content)), token), token);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Show()
    {
        ShowWindow(hwnd, 5);
        SetForegroundWindow(hwnd);
        SetFocus(input);
    }

    public void Dispose()
    {
        if (!self.IsAllocated)
            return;
        nint window = hwnd;
        hwnd = 0;
        if (window != 0)
            DestroyWindow(window);
        stopping.Cancel();
        stopping.Dispose();
        if (building is { } pending)
        {
            _ = pending.ContinueWith(static task =>
            {
                if (task.IsCompletedSuccessfully)
                    task.Result.Dispose();
                else
                    _ = task.Exception;
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        search?.Dispose();
        renderer.Dispose();
        foreach (nint resource in new[] { font, background, inputBackground })
            if (resource != 0)
                DeleteObject(resource);
        self.Free();
        closed();
    }

    private static byte[] DialogTemplate()
    {
        const uint visibleChild = 0x50000000, tabStop = 0x10000, ownerDrawStatic = 0x0d;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        void WriteText(string value)
        {
            foreach (char character in value)
                writer.Write((ushort)character);
            writer.Write((ushort)0);
        }
        void Item(ushort id, ushort kind, string title, uint style, uint extended = 0)
        {
            while ((stream.Position & 3) != 0)
                writer.Write((byte)0);
            writer.Write(style);
            writer.Write(extended);
            writer.Write(0L); // Initial position and size; replaced in Place().
            writer.Write(id);
            writer.Write(ushort.MaxValue);
            writer.Write(kind);
            WriteText(title);
            writer.Write((ushort)0);
        }

        writer.Write(0x86000040u); // WS_POPUP, WS_CLIPSIBLINGS, WS_CLIPCHILDREN, DS_SETFONT.
        writer.Write(0x80u); // WS_EX_TOOLWINDOW.
        writer.Write((ushort)5);
        writer.Write(0L);
        writer.Write(0); // No menu or custom window class.
        WriteText("桌匣快捷搜索");
        writer.Write((ushort)9);
        WriteText("Segoe UI");
        Item(LabelId, 0x82, "搜索便签或待办", visibleChild | ownerDrawStatic);
        Item(InputId, 0x81, "", visibleChild | tabStop | 0x80, 0x200);
        Item(CategoryId, 0x82, "全部", visibleChild | ownerDrawStatic);
        Item(StatusId, 0x82, "正在读取便签和待办…", visibleChild | ownerDrawStatic);
        Item(ResultsId, 0x83, "", 0x40000000 | tabStop | 0x200000 | 0x0151); // Initially hidden.
        return stream.ToArray();
    }

    private void Place()
    {
        FenceMonitor[] monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            throw new InvalidOperationException("找不到可显示快捷搜索的屏幕。");
        FenceMonitor selected;
        if (GetWindowRect(GetForegroundWindow(), out var front) && front.Right > front.Left && front.Bottom > front.Top)
            selected = FenceMonitors.FindForBounds(monitors, Rectangle.FromLTRB(front.Left, front.Top, front.Right, front.Bottom));
        else
            selected = monitors.FirstOrDefault(screen => screen.Display.IsPrimary, monitors[0]);
        var work = selected.Display.WorkArea;
        var (left, top) = selected.ToScreen(work);
        double scale = selected.Display.DpiScale;
        int workWidth = (int)Math.Round(work.Width * scale), workHeight = (int)Math.Round(work.Height * scale);
        int width = Math.Min(workWidth, (int)Math.Round(QuickSearchRenderer.Width * scale));
        int height = Math.Min(workHeight, (int)Math.Round(QuickSearchRenderer.Height * scale));
        if (!SetWindowPos(hwnd, -1, left + (workWidth - width) / 2, top + (workHeight - height) / 2, width, height, 0x10))
            throw new Win32Exception();
        uint ncRenderingEnabled = 2;
        DwmSetWindowAttribute(hwnd, 2, in ncRenderingEnabled, sizeof(uint));
        Rect margin = new() { Left = 1, Top = 1, Right = 1, Bottom = 1 };
        DwmExtendFrameIntoClientArea(hwnd, in margin);
        Layout();
    }

    private void Layout()
    {
        uint dpi = GetDpiForWindow(hwnd);
        int Dip(int value) => (int)((value * dpi + 48) / 96);
        GetClientRect(hwnd, out var bounds);
        int left = Dip(16), width = Math.Max(1, bounds.Right - 2 * left);
        int diameter = Dip(QuickSearchRenderer.Radius) * 2;
        nint round = CreateRoundRectRgn(0, 0, bounds.Right + 1, bounds.Bottom + 1, diameter, diameter);
        if (round != 0 && SetWindowRgn(hwnd, round, true) == 0)
            DeleteObject(round);
        nint freshFont = CreateFontW(-Dip(QuickSearchRenderer.InputSize), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI Variable");
        if (freshFont != 0)
        {
            SendMessageW(input, 0x30, (nuint)freshFont, 1); // WM_SETFONT
            if (font != 0)
                DeleteObject(font);
            font = freshFont;
        }
        MoveWindow(label, left, Dip(10), width, Dip(20), true);
        MoveWindow(input, left, Dip(32), width, Dip(30), true);
        MoveWindow(grouping, left, Dip(66), width, Dip(24), true);
        MoveWindow(status, left, Dip(94), width, Dip(30), true);
        MoveWindow(list, left, Dip(94), width, Math.Max(1, bounds.Bottom - Dip(106)), true);
        SendMessageW(list, LbSetItemHeight, 0, Dip(32));
    }

    private void FinishLoading()
    {
        if (building is not { IsCompleted: true } task)
            return;
        KillTimer(hwnd, 1);
        building = null;
        try
        {
            search = task.GetAwaiter().GetResult();
            Refresh();
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            SetWindowTextW(status, "无法读取搜索数据");
        }
    }

    private void Refresh()
    {
        if (search is null)
            return;
        char* buffer = stackalloc char[QueryLimit + 1];
        int length = GetWindowTextW(input, buffer, QueryLimit + 1);
        try { results = search.Find(new string(buffer, 0, length), category); }
        catch (SqliteException)
        {
            UpdateResults([], "暂时无法搜索");
            return;
        }
        UpdateResults(results, length == 0 ? string.Empty : "没有匹配结果");
    }

    private void UpdateResults(IReadOnlyList<SearchResult> matches, string emptyMessage)
    {
        results = matches;
        SendMessageW(list, 0x0b, 0, 0); // WM_SETREDRAW
        SendMessageW(list, LbResetContent, 0, 0);
        foreach (var match in matches)
            SendText(list, LbAddString, 0, RowText(match));
        if (matches.Count != 0)
            SendMessageW(list, LbSetCurSel, 0, 0);
        SendMessageW(list, 0x0b, 1, 0);
        ShowWindow(list, matches.Count == 0 ? 0 : 5);
        ShowWindow(status, matches.Count == 0 && emptyMessage.Length != 0 ? 5 : 0);
        SetWindowTextW(status, emptyMessage);
        InvalidateRect(list, 0, true);
    }

    private void ChangeCategory(bool reverse)
    {
        category = (SearchCategory)(((int)category + (reverse ? 2 : 1)) % 3);
        SetWindowTextW(grouping, category switch { SearchCategory.Notes => "便签", SearchCategory.Todos => "待办", _ => "全部" });
        Refresh();
        SetFocus(input);
    }

    private void MoveSelection(int step)
    {
        if (results.Count == 0)
            return;
        int selected = (int)SendMessageW(list, LbGetCurSel, 0, 0);
        SendMessageW(list, LbSetCurSel, (nuint)Math.Clamp(selected + step, 0, results.Count - 1), 0);
    }

    private void Accept()
    {
        int selected = (int)SendMessageW(list, LbGetCurSel, 0, 0);
        if ((uint)selected >= results.Count)
            return;
        SearchResult result = results[selected];
        Dispose();
        open(owner, result);
    }

    private static string RowText(SearchResult result) => $"{(result.Category == SearchCategory.Notes ? "便签" : "待办")} · {result.Label}";

    private bool Draw(in DrawItem item)
    {
        string text;
        if (item.Control == list)
        {
            if (item.Index >= results.Count)
                return false;
            text = RowText(results[(int)item.Index]);
        }
        else
        {
            char* title = stackalloc char[64];
            int length = GetWindowTextW(item.Control, title, 64);
            text = new string(title, 0, length);
        }
        Rect rect = item.Bounds;
        try
        {
            renderer.Draw(item.Dc, rect.Left, rect.Top, rect.Right, rect.Bottom, GetDpiForWindow(hwnd), text, (item.State & 1) != 0);
        }
        catch (Exception error) when (error is COMException or Win32Exception)
        {
            FillRect(item.Dc, in rect, background);
            SetTextColor(item.Dc, renderer.Foreground);
            SetBkColor(item.Dc, renderer.Background);
            DrawTextW(item.Dc, text, text.Length, ref rect, 0x8824);
        }
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DialogProc(nint window, uint message, nuint wParam, nint lParam)
    {
        int userOffset = 2 * IntPtr.Size;
        if (message == WmInitDialog)
        {
            SetWindowLongPtrW(window, userOffset, lParam);
            return 1;
        }
        nint state = GetWindowLongPtrW(window, userOffset);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not QuickSearchWindow { hwnd: not 0 } panel)
            return 0;
        switch (message)
        {
            case WmClose:
                panel.Dispose();
                return 1;
            case WmActivate:
                if ((wParam & 0xffff) != 0)
                    panel.active = true;
                else if (panel.active)
                    PostMessageW(window, WmClose, 0, 0);
                break;
            case WmTimer when wParam == 1:
                panel.FinishLoading();
                return 1;
            case WmDpiChanged when panel.input != 0:
                var bounds = *(Rect*)lParam;
                SetWindowPos(window, 0, bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, 0x14);
                panel.Layout();
                return 1;
            case WmEditColor:
                SetTextColor((nint)wParam, panel.renderer.Foreground);
                SetBkColor((nint)wParam, panel.renderer.InputBackground);
                return panel.inputBackground;
            case WmListColor:
                SetTextColor((nint)wParam, panel.renderer.Foreground);
                SetBkColor((nint)wParam, panel.renderer.Background);
                return panel.background;
            case WmEraseBackground:
                GetClientRect(window, out var client);
                FillRect((nint)wParam, in client, panel.background);
                return 1;
            case WmDrawItem:
                return panel.Draw(in *(DrawItem*)lParam) ? 1 : 0;
            case WmCommand when (wParam & 0xffff) == InputId && (wParam >> 16) == 0x300:
                panel.Refresh();
                return 1;
            case WmCommand when (wParam & 0xffff) == ResultsId && (wParam >> 16) == 2:
            case WmAccept:
                panel.Accept();
                return 1;
        }
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint KeyboardProc(nint window, uint message, nuint key, nint parameter, nuint id, nuint reference)
    {
        var panel = (QuickSearchWindow)GCHandle.FromIntPtr((nint)reference).Target!;
        if (message == 0x10D) // WM_IME_STARTCOMPOSITION
            panel.composing = true;
        else if (message == 0x10E)
            panel.composing = false;
        if (!panel.composing && message == 0x100)
        {
            switch (key)
            {
                case 9: panel.ChangeCategory(GetKeyState(0x10) < 0); return 0;
                case 13: PostMessageW(panel.hwnd, WmAccept, 0, 0); return 0;
                case 27: PostMessageW(panel.hwnd, WmClose, 0, 0); return 0;
                case 38: panel.MoveSelection(-1); return 0;
                case 40: panel.MoveSelection(1); return 0;
            }
        }
        if (!panel.composing && message == 0x102 && key is 9 or 13 or 27)
            return 0;
        return DefSubclassProc(window, message, key, parameter);
    }
}
