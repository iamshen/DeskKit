using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using DeskKit.Host.Rendering;
using DeskKit.Search;
using DeskKit.Shell.Desktop;
using Microsoft.Data.Sqlite;

namespace DeskKit.App;

internal sealed class QuickSearchSession(string dataDirectory, string cacheDirectory, TodoPanelSession todos, NoteSession notes,
    bool preview = false, string? everythingInstance = null) : IDisposable
{
    private QuickSearchWindow? window;
    private Task? rebuilding;

    public void Show(nint owner) => Show(owner, null);
    public void ShowRecent(nint owner) => Show(owner, SearchCategory.Recent);

    private void Show(nint owner, SearchCategory? selectedCategory)
    {
        if (rebuilding is { IsCompleted: false })
            return;
        rebuilding = null;
        try
        {
            window ??= new QuickSearchWindow(owner, dataDirectory, cacheDirectory, preview, everythingInstance, Open, () => window = null);
            if (selectedCategory is { } category) window.SelectCategory(category);
            TrayIcon.CancelIdleReclaim();
            window.Show();
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            StartupDialog.ShowSearchError(owner, error.Message);
        }
    }

    public Task RebuildIndex(CancellationToken token)
    {
        if (rebuilding is { IsCompleted: false })
            return rebuilding;
        Close();
        return rebuilding = Task.Factory.StartNew(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            LocalFileIndex.Rebuild(cacheDirectory, FileSearchRoots.Read(dataDirectory), token);
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public void Close() => window?.Dispose();
    public void ReloadWidgets() => window?.ReloadWidgets();
    public void Dispose() => Close();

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
    private const uint WmDpiChanged = 0x02E0, WmAccept = 0x8064, WmCheckFocus = 0x8065;
    private const uint LbAddString = 0x180, LbResetContent = 0x184, LbSetCurSel = 0x186, LbGetCurSel = 0x188, LbSetItemHeight = 0x1A0;
    private const int QueryLimit = 256;
    private readonly nint owner;
    private readonly string dataDirectory;
    private readonly string cacheDirectory;
    private readonly bool preferEverything;
    private readonly bool preview;
    private readonly string? everythingInstance;
    private readonly Action<nint, SearchResult> open;
    private readonly Action closed;
    private readonly QuickSearchRenderer renderer = new();
    private readonly CancellationTokenSource stopping = new();
    private IReadOnlyList<SearchResult> results = [];
    private SearchCategory category;
    private Task<QuickSearchIndex>? building;
    private CancellationTokenSource? widgetBuildCancellation;
    private QuickSearchIndex? search;
    private Task<LocalFileIndex>? scanning;
    private LocalFileIndex? files;
    private bool widgetSearchFailed, fileSearchFailed;
    private GCHandle self;
    private nint hwnd, input, list, label, grouping, status, background, font;
    private bool active, expanded;
    private int expandedHeight;
    private bool composing;

    public QuickSearchWindow(nint owner, string dataDirectory, string cacheDirectory, bool preview, string? everythingInstance,
        Action<nint, SearchResult> open, Action closed)
    {
        this.owner = owner;
        this.dataDirectory = dataDirectory;
        this.cacheDirectory = cacheDirectory;
        this.preview = preview;
        preferEverything = FileSearchRoots.PreferEverything(dataDirectory, preview);
        this.everythingInstance = everythingInstance;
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

            nint state = GCHandle.ToIntPtr(self);
            if (background == 0 || !SetWindowSubclass(input, &KeyboardProc, 1, state) ||
                !SetWindowSubclass(list, &KeyboardProc, 1, state))
                throw new Win32Exception();
            SendMessageW(input, 0x00C5, QueryLimit, 0); // EM_SETLIMITTEXT
            if (!CustomCue)
                fixed (char* cue = InputCue)
                    SendMessageW(input, 0x1501, 1, (nint)cue); // EM_SETCUEBANNER
            Place();
            ReloadWidgets();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void ReloadWidgets()
    {
        if (SetTimer(hwnd, 1, 25, 0) == 0)
            throw new Win32Exception();
        CancelWidgetBuild();
        search?.Dispose();
        search = null;
        widgetSearchFailed = false;
        widgetBuildCancellation = new();
        CancellationToken token = widgetBuildCancellation.Token;
        building = Task.Run(() => BuildPanelIndex(dataDirectory, cacheDirectory, preview, token), token);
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
        CancelPathQuery();
        CancelWidgetBuild();
        stopping.Cancel();
        stopping.Dispose();
        ReleaseWhenReady(scanning);
        search?.Dispose();
        files?.Dispose();
        renderer.Dispose();
        foreach (nint resource in new[] { font, background })
            if (resource != 0)
                DeleteObject(resource);
        self.Free();
        closed();
        TrayIcon.ScheduleIdleReclaim();
    }

    private void CancelWidgetBuild()
    {
        var cancellation = widgetBuildCancellation;
        widgetBuildCancellation = null;
        cancellation?.Cancel();
        ReleaseWhenReady(building, cancellation);
        building = null;
    }

    private static void ReleaseWhenReady<T>(Task<T>? pending, CancellationTokenSource? cancellation = null)
        where T : IDisposable
    {
        if (pending is null)
        {
            cancellation?.Dispose();
            return;
        }

        _ = pending.ContinueWith(static (task, state) =>
        {
            try
            {
                if (task.IsCompletedSuccessfully)
                    task.Result.Dispose();
                else
                    _ = task.Exception;
            }
            finally { ((CancellationTokenSource?)state)?.Dispose(); }
        }, cancellation, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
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
        WriteText("DeskKit 快捷搜索");
        writer.Write((ushort)9);
        WriteText("Segoe UI");
        Item(LabelId, 0x82, "搜索 DeskKit 与文件", visibleChild | ownerDrawStatic);
        Item(InputId, 0x81, "", visibleChild | tabStop | 0x80);
        Item(CategoryId, 0x82, "全部", visibleChild | ownerDrawStatic | 0x100); // SS_NOTIFY
        Item(StatusId, 0x82, "正在加载…", visibleChild | ownerDrawStatic);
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
        expandedHeight = Math.Min(workHeight, (int)Math.Round(QuickSearchRenderer.Height * scale));
        int height = Math.Min(expandedHeight, (int)Math.Round(QuickSearchRenderer.BarHeight * scale));
        if (!SetWindowPos(hwnd, -1, left + (workWidth - width) / 2, top + (workHeight - expandedHeight) / 2, width, height, 0x10))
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
        int labelWidth = Math.Min(Dip(30), width / 3);
        int groupWidth = Math.Min(Dip(94), width / 4);
        MoveWindow(label, left, Dip(9), labelWidth, Dip(30), true);
        MoveWindow(input, left + labelWidth, Dip(14), Math.Max(1, width - labelWidth - groupWidth), Dip(24), true);
        MoveWindow(grouping, left + width - groupWidth, Dip(9), groupWidth, Dip(30), true);
        MoveWindow(status, left, Dip(52), width, Dip(30), true);
        MoveWindow(list, left, Dip(52), width, Math.Max(1, bounds.Bottom - Dip(64)), true);
        SendMessageW(list, LbSetItemHeight, 0, Dip(32));
    }

    private const string InputCue = "搜索文件、应用、便签和待办";
    // The system EDIT cue uses gray text even on a dark custom background.
    private bool CustomCue => renderer.Foreground > renderer.Background;

    private void DrawInputCue()
    {
        if (composing || font == 0 || SendMessageW(input, 0x000E, 0, 0) != 0) // WM_GETTEXTLENGTH
            return;
        Rect bounds = default;
        SendMessageW(input, 0x00B2, 0, (nint)(&bounds)); // EM_GETRECT
        nint dc = GetDC(input);
        if (dc == 0)
            return;
        nint previous = SelectObject(dc, font);
        try
        {
            SetTextColor(dc, renderer.Foreground);
            SetBkColor(dc, renderer.Background);
            DrawTextW(dc, InputCue, InputCue.Length, ref bounds, 0x8820);
        }
        finally
        {
            SelectObject(dc, previous);
            ReleaseDC(input, dc);
        }
    }

    private void FinishLoading()
    {
        bool updatedWidgets = Complete(ref building, ref search, ref widgetSearchFailed);
        if (updatedWidgets)
        {
            widgetBuildCancellation?.Dispose();
            widgetBuildCancellation = null;
        }
        bool updatedFiles = Complete(ref scanning, ref files, ref fileSearchFailed);
        bool updatedEverything = FinishEverything();
        if (building is null && scanning is null && queryingFiles is null)
            KillTimer(hwnd, 1);
        if (updatedWidgets || updatedFiles || updatedEverything)
            Refresh(keepSelection: true);
    }

    private static bool Complete<T>(ref Task<T>? pending, ref T? ready, ref bool failed) where T : class
    {
        if (pending is not { IsCompleted: true } task)
            return false;
        pending = null;
        try { ready = task.GetAwaiter().GetResult(); }
        catch (Exception error) when (TodoPanel.IsOperationError(error) || error is JsonException or ArgumentException) { failed = true; }
        return true;
    }

    private void Refresh(bool keepSelection = false)
    {
        char* buffer = stackalloc char[QueryLimit + 1];
        int length = GetWindowTextW(input, buffer, QueryLimit + 1);
        string query = new(buffer, 0, length);
        bool showResults = !string.IsNullOrWhiteSpace(query) || category == SearchCategory.Recent;
        expanded = showResults;
        bool includeWidgets = category != SearchCategory.Files;
        bool includeFiles = category is SearchCategory.All or SearchCategory.Files;
        EnsurePathQuery(includeFiles ? query.Trim() : string.Empty);
        if (!showResults)
        {
            UpdateResults([], string.Empty);
            return;
        }
        IReadOnlyList<SearchResult> widgets = [], paths = [];
        try
        {
            if (includeWidgets && search is not null)
                widgets = search.Find(query, category);
            if (includeFiles)
                paths = everythingResults ?? (queryingFiles is null ? files?.Find(query) : null) ?? [];
        }
        catch (SqliteException)
        {
            UpdateResults([], "暂时无法搜索");
            return;
        }
        bool pending = includeWidgets && building is not null || includeFiles && (queryingFiles is not null || scanning is not null);
        bool failed = includeWidgets && widgetSearchFailed || includeFiles && fileSearchFailed && everythingResults is null;
        string emptyMessage = pending ? "正在加载…" : failed ? "无法读取部分搜索数据" : string.IsNullOrWhiteSpace(query) ? "暂无最近文档" : "没有匹配结果";
        UpdateResults(Merge(widgets, paths), emptyMessage, keepSelection);
    }

    private static IReadOnlyList<SearchResult> Merge(IReadOnlyList<SearchResult> widgets, IReadOnlyList<SearchResult> files)
    {
        if (widgets.Count == 0)
            return files;
        if (files.Count == 0)
            return widgets;
        List<SearchResult> mixed = [];
        for (int index = 0; index < Math.Max(widgets.Count, files.Count) && mixed.Count < QuickSearchIndex.ResultLimit; index++)
        {
            if (index < widgets.Count)
                AddUnique(widgets[index]);
            if (index < files.Count && mixed.Count < QuickSearchIndex.ResultLimit)
                AddUnique(files[index]);
        }
        return mixed;

        void AddUnique(SearchResult result)
        {
            if (!result.IsPath || !mixed.Any(item => item.IsPath && item.Id.Equals(result.Id, StringComparison.OrdinalIgnoreCase)))
                mixed.Add(result);
        }
    }

    private int PanelHeight(int dpi)
    {
        int height = expanded ? Math.Min(QuickSearchRenderer.Height, 64 + 32 * Math.Max(1, results.Count))
            : QuickSearchRenderer.BarHeight;
        return Math.Min(expandedHeight, (height * dpi + 48) / 96);
    }

    private void UpdateResults(IReadOnlyList<SearchResult> matches, string emptyMessage, bool keepSelection = false)
    {
        SearchResult? previous = keepSelection ? Selected() : null;
        results = matches;
        int height = PanelHeight((int)GetDpiForWindow(hwnd));
        if (GetWindowRect(hwnd, out var bounds) && bounds.Bottom - bounds.Top != height &&
            SetWindowPos(hwnd, 0, 0, 0, bounds.Right - bounds.Left, height, 0x16))
            Layout();
        SendMessageW(list, 0x0b, 0, 0); // WM_SETREDRAW
        SendMessageW(list, LbResetContent, 0, 0);
        int selected = 0;
        for (int index = 0; index < matches.Count; index++)
        {
            SendText(list, LbAddString, 0, RowText(matches[index]));
            if (previous == matches[index])
                selected = index;
        }
        if (matches.Count != 0)
            SendMessageW(list, LbSetCurSel, (nuint)selected, 0);
        SendMessageW(list, 0x0b, 1, 0);
        ShowWindow(list, matches.Count == 0 ? 0 : 5);
        ShowWindow(status, matches.Count == 0 && emptyMessage.Length != 0 ? 5 : 0);
        SetWindowTextW(status, emptyMessage);
        InvalidateRect(list, 0, true);
    }

    private void ChangeCategory(bool reverse)
    {
        const int categoryCount = 6;
        SelectCategory((SearchCategory)(((int)category + (reverse ? categoryCount - 1 : 1)) % categoryCount));
    }

    internal void SelectCategory(SearchCategory selectedCategory)
    {
        category = selectedCategory;
        SetWindowTextW(grouping, category switch
        {
            SearchCategory.Notes => "便签", SearchCategory.Todos => "待办", SearchCategory.Files => "文件",
            SearchCategory.Applications => "应用", SearchCategory.Recent => "最近文档", _ => "全部"
        });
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

    private SearchResult? Selected()
    {
        int selected = (int)SendMessageW(list, LbGetCurSel, 0, 0);
        return (uint)selected < results.Count ? results[selected] : null;
    }

    private void Accept(bool reveal)
    {
        if (Selected() is not { } result || reveal && !result.IsPath)
            return;
        Dispose();
        try
        {
            if (reveal)
                SearchPathActions.Reveal(result.Id);
            else if (result.IsPath)
            {
                SearchPathActions.Open(result.Id);
                RecentDocumentHistory.Record(cacheDirectory, result.Id);
            }
            else
                open(owner, result);
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error) || error is ArgumentException)
        {
            StartupDialog.ShowSearchError(owner, error.Message);
        }
    }

    private bool CopyPath(nint control)
    {
        if (control == input)
        {
            nuint selection = (nuint)SendMessageW(input, 0x00b0, 0, 0); // EM_GETSEL
            if ((selection & 0xffff) != (selection >> 16))
                return false;
        }
        if (Selected() is not { IsPath: true } result)
            return false;
        try { SearchPathActions.CopyPath(hwnd, result.Id); }
        catch (Exception error) when (TodoPanel.IsOperationError(error) || error is ArgumentException)
        {
            StartupDialog.ShowSearchError(hwnd, error.Message);
        }
        return true;
    }

    private static string RowText(SearchResult result) => result.Category switch
    {
        SearchCategory.Notes => $"便签 · {result.Label}",
        SearchCategory.Todos => $"待办 · {result.Label}",
        SearchCategory.Applications => $"应用 · {result.Label} · {Path.GetDirectoryName(result.Id)}",
        SearchCategory.Recent => $"最近 · {result.Label} · {Path.GetDirectoryName(result.Id)}",
        _ => $"{result.Label} · {Path.GetDirectoryName(result.Id)}"
    };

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
            renderer.Draw(item.Dc, rect.Left, rect.Top, rect.Right, rect.Bottom, GetDpiForWindow(hwnd), text, (item.State & 1) != 0, item.Control == label);
        }
        catch (Exception error) when (error is COMException or Win32Exception)
        {
            FillRect(item.Dc, in rect, background);
            SetTextColor(item.Dc, renderer.Foreground);
            SetBkColor(item.Dc, renderer.Background);
            DrawTextW(item.Dc, text, text.Length, ref rect, 0x8824);
        }
        if (item.Control == list && (item.State & 0x10) != 0) // ODS_FOCUS
            DrawFocusRect(item.Dc, in rect);
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DialogProc(nint window, uint message, nuint wParam, nint lParam)
    {
        int userOffset = 2 * IntPtr.Size;
        if (message == WmInitDialog)
        {
            WindowIcon.Apply(window);
            SetWindowLongPtrW(window, userOffset, lParam);
            return 1;
        }
        nint state = GetWindowLongPtrW(window, userOffset);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not QuickSearchWindow { hwnd: not 0 } panel)
            return 0;
        switch (message)
        {
            case WmCheckFocus:
                if (GetForegroundWindow() != window)
                    panel.Dispose();
                return 1;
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
                var target = FenceMonitors.FindForBounds(FenceMonitors.Read(),
                    Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
                int dpi = (int)(wParam & 0xffff);
                var area = target.Display.WorkArea;
                var (left, top) = target.ToScreen(area);
                int width = (int)Math.Round(Math.Min(area.Width, QuickSearchRenderer.Width) * dpi / 96d);
                panel.expandedHeight = (int)Math.Round(Math.Min(area.Height, QuickSearchRenderer.Height) * dpi / 96d);
                int height = panel.PanelHeight(dpi);
                int x = Math.Clamp(bounds.Left, left, left + (int)Math.Round(area.Width * dpi / 96d) - width);
                int y = Math.Clamp(bounds.Top, top, top + (int)Math.Round(area.Height * dpi / 96d) - panel.expandedHeight);
                SetWindowPos(window, 0, x, y, width, height, 0x14);
                panel.Layout();
                return 1;
            case WmEditColor:
                SetTextColor((nint)wParam, panel.renderer.Foreground);
                SetBkColor((nint)wParam, panel.renderer.Background);
                return panel.background;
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
            case WmCommand when wParam == CategoryId:
                panel.ChangeCategory(false);
                return 1;
            case WmCommand when (wParam & 0xffff) == InputId && (wParam >> 16) == 0x300:
                panel.Refresh();
                return 1;
            case WmCommand when (wParam & 0xffff) == ResultsId && (wParam >> 16) == 2:
                panel.Accept(false);
                return 1;
            case WmAccept:
                panel.Accept(wParam != 0);
                return 1;
        }
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint KeyboardProc(nint window, uint message, nuint key, nint parameter, nuint id, nuint reference)
    {
        var panel = (QuickSearchWindow)GCHandle.FromIntPtr((nint)reference).Target!;
        if (window == panel.input && message == 0x000F && panel.CustomCue) // WM_PAINT
        {
            nint result = DefSubclassProc(window, message, key, parameter);
            panel.DrawInputCue();
            return result;
        }
        if (message == 0x0008 && panel.hwnd != 0) // WM_KILLFOCUS
            PostMessageW(panel.hwnd, WmCheckFocus, 0, 0);
        if (message == 0x10D) // WM_IME_STARTCOMPOSITION
        {
            panel.composing = true;
            if (panel.CustomCue)
                InvalidateRect(panel.input, 0, true);
        }
        else if (message == 0x10E)
        {
            panel.composing = false;
            if (panel.CustomCue)
                InvalidateRect(panel.input, 0, true);
        }
        if (!panel.composing && message == 0x100)
        {
            switch (key)
            {
                case 9: panel.ChangeCategory(GetKeyState(0x10) < 0); return 0;
                case 13: PostMessageW(panel.hwnd, WmAccept, GetKeyState(0x11) < 0 ? 1u : 0u, 0); return 0;
                case 27: PostMessageW(panel.hwnd, WmClose, 0, 0); return 0;
                case 38: panel.MoveSelection(-1); return 0;
                case 40: panel.MoveSelection(1); return 0;
            }
        }
        if (!panel.composing && message == 0x102 && key == 3 && panel.CopyPath(window))
            return 0;
        if (!panel.composing && message == 0x102 && key is 9 or 13 or 27)
            return 0;
        return DefSubclassProc(window, message, key, parameter);
    }
}
