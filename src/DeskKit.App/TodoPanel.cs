using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Settings;
using DeskKit.Host.Rendering;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.App;

internal sealed class TodoPanelSession(string dataDirectory, bool desktopHosted = false) : IDisposable
{
    private TodoPanel? panel;

    internal nint WidgetWindow => panel?.WidgetWindow ?? 0;
    public bool HasDraft => panel?.HasDraft == true;
    public void Reload() => panel?.ReloadFromStore();

    public void Show(nint owner) => ShowItem(owner, null);

    public void ShowItem(nint owner, string? selectedId)
    {
        try
        {
            panel ??= new TodoPanel(dataDirectory, desktopHosted, new TodoStore(dataDirectory), TodoDisplay.Read(dataDirectory), () => panel = null);
            panel.Show(selectedId);
        }
        catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
        {
            TodoPanel.ShowError(owner, error);
        }
    }

    public void Dispose() => panel?.Dispose();

    public void SetDesktopVisible(bool show) => panel?.SetDesktopVisible(show);

    public void RefreshPosition() => panel?.RefreshPosition();
    public void ThemeChanged() => panel?.ThemeChanged();

    public void ApplyDisplay(TodoDisplay display) => panel?.ApplyDisplay(display);
}

internal sealed unsafe partial class TodoPanel : IDisposable
{
    private const int InputLabelId = 101, InputId = 102, ListLabelId = 103, ListId = 104;
    private const int FilterLabelId = 105, FilterId = 106, NewListId = 107, MoveId = 108;
    private const int EditId = 109, FoldCompletedId = 110, PriorityId = 201, DueId = 202, RepeatId = 205, ReminderModeId = 207;
    private const uint WmClose = 0x10, WmSize = 0x05, WmDrawItem = 0x2B, WmInitDialog = 0x110;
    private const uint WmSetRedraw = 0x0B, WmKeyDown = 0x100, WmChar = 0x102, WmLeftButtonUp = 0x202;
    private const uint LbAddString = 0x180, LbResetContent = 0x184, LbSetCurSel = 0x186, LbGetCurSel = 0x188;
    private const uint LbGetItemRect = 0x198, LbSetItemHeight = 0x1A0, LbItemFromPoint = 0x1A9;
    private const uint CbAddString = 0x143, CbGetCurSel = 0x147, CbResetContent = 0x14B, CbSetCurSel = 0x14E;
    private static readonly string[] StandardFilters = ["全部", "今日", "已完成"];
    private readonly TodoStore store;
    private readonly Action closed;
    private readonly bool modern;
    private TodoRowRenderer? renderer;
    private WidgetDrawingIdle drawingIdle;
    private WidgetPanelWindow? placement;
    private GCHandle self;
    private nint window, input, list, filter, move, edit, completedGroup;
    private IReadOnlyList<TodoItem> items = [];
    private string[] names = [];
    private TodoDisplay display;
    private bool completedExpanded, showCompletedGroup, composing;

    internal nint WidgetWindow => window;
    public bool HasDraft => composing || !WidgetLiveSync.WindowEnabled(window) || GetWindowTextLengthW(input) > 0;

    public TodoPanel(string directory, bool desktopHosted, TodoStore store, TodoDisplay display, Action closed)
    {
        this.store = store;
        this.display = display;
        this.closed = closed;
        modern = desktopHosted;
        self = GCHandle.Alloc(this);
        try
        {
            fixed (byte* template = BuildDialogTemplate(desktop: modern))
                window = CreateDialogIndirectParamW(GetModuleHandleW(null), template, 0, &DialogProc, GCHandle.ToIntPtr(self));
            if (window == 0)
                throw new Win32Exception();
            input = GetDlgItem(window, InputId);
            list = GetDlgItem(window, ListId);
            filter = GetDlgItem(window, FilterId);
            move = GetDlgItem(window, MoveId);
            edit = GetDlgItem(window, EditId);
            completedGroup = GetDlgItem(window, FoldCompletedId);
            nint state = GCHandle.ToIntPtr(self);
            nint[] controls = modern ? [input, list, filter, completedGroup] :
                [input, list, filter, move, edit, completedGroup, GetDlgItem(window, NewListId)];
            foreach (nint control in controls)
            {
                if (!SetWindowSubclass(control, &ControlProc, 1, state))
                    throw new Win32Exception();
            }
            if (!modern) SendText(input, 0x1501, 0, "输入后按 Enter"); // EM_SETCUEBANNER
            Layout();
            LoadFilters();
            Reload();
            placement = new(window, directory, "todo_window", "待办", desktopHosted);
            placement.Initialize();
            if (modern) InitializeDesktop();
            else NativeControls.Attach(window, emphasizeDefault: false);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private DesktopWidgetVisibility desktopVisibility;
    public void SetDesktopVisible(bool show) => desktopVisibility.Apply(window, show);

    public void Show(string? selectedId)
    {
        if (selectedId is not null)
        {
            completedExpanded = false;
            SendMessageW(filter, CbSetCurSel, 0, 0);
            Reload(selectedId, revealSelected: true);
        }
        desktopVisibility = default;
        ShowWindow(window, 5);
        placement?.AfterShow();
        SetForegroundWindow(window);
        SetFocus(selectedId is null ? input : list);
    }

    public void RefreshPosition() => placement?.DisplayChanged();

    public void ThemeChanged()
    {
        renderer?.InvalidatePalette();
        InvalidateRect(list, 0, true);
        if (modern) RefreshDesktopPalette();
    }

    public void ReloadFromStore()
    {
        int selected = SelectedTask();
        string? selectedId = (uint)selected < (uint)items.Count ? items[selected].Id : null;
        var (view, name) = Selection();
        LoadFilters(name);
        if (view is TodoView.Today or TodoView.Completed)
            SendMessageW(filter, CbSetCurSel, view == TodoView.Today ? 1u : 2u, 0);
        Reload(selectedId);
    }

    public void ApplyDisplay(TodoDisplay value)
    {
        display = value;
        completedExpanded = false;
        int selected = SelectedTask();
        Reload((uint)selected < (uint)items.Count ? items[selected].Id : null);
    }

    public void Dispose()
    {
        if (!self.IsAllocated)
            return;
        placement?.Dispose();
        nint hwnd = window;
        window = 0;
        if (hwnd != 0)
            DestroyWindow(hwnd);
        ReleaseDrawing();
        if (desktopBrush != 0) DeleteObject(desktopBrush);
        desktopBrush = 0;
        self.Free();
        closed();
    }

    private void ReleaseDrawing()
    {
        renderer?.Dispose();
        renderer = null;
        desktopHeader?.Dispose();
        desktopHeader = null;
    }

    private enum DialogMode { Panel, NewList, MoveList, Details }

    private static byte[] BuildDialogTemplate(DialogMode mode = DialogMode.Panel, bool desktop = false)
    {
        const uint visibleChild = 0x50000000, tabStop = 0x10000;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        void Text(string text)
        {
            foreach (char character in text)
                writer.Write((ushort)character);
            writer.Write((ushort)0);
        }
        void Item(short x, short y, short width, short height, ushort id, ushort kind, string title, uint style, uint extended = 0)
        {
            while ((stream.Position & 3) != 0)
                writer.Write((byte)0);
            writer.Write(!desktop && kind == 0x85 ? style | NativeControls.ComboRows : style);
            writer.Write(extended);
            writer.Write(x);
            writer.Write(y);
            writer.Write(width);
            writer.Write(height);
            writer.Write(id);
            writer.Write(ushort.MaxValue);
            writer.Write(kind);
            Text(title);
            writer.Write((ushort)0);
        }

        writer.Write(mode == DialogMode.Panel ? 0x80CC0840u : 0x80C80840u);
        writer.Write(desktop && mode == DialogMode.Panel ? 0x80u : 0u); // WS_EX_TOOLWINDOW only for the frameless widget.
        writer.Write((ushort)(mode switch { DialogMode.Panel => desktop ? 11 : 10, DialogMode.Details => 12, _ => 4 }));
        writer.Write(0); // x/y
        writer.Write((short)216);
        writer.Write((short)(mode switch { DialogMode.Panel => 224, DialogMode.Details => 196, _ => 69 }));
        writer.Write(0); // No menu or custom class.
        Text(mode switch { DialogMode.NewList => "新建清单", DialogMode.MoveList => "移到清单", DialogMode.Details => "编辑待办", _ => "待办" });
        writer.Write((ushort)9);
        Text("Segoe UI");
        if (mode == DialogMode.Details)
        {
            Item(6, 6, 200, 10, InputLabelId, 0x82, "待办正文", visibleChild);
            Item(6, 17, 200, 15, InputId, 0x81, "", visibleChild | tabStop | 0x80, 0x200);
            Item(6, 38, 200, 10, 203, 0x82, "优先级", visibleChild);
            Item(6, 49, 200, 80, PriorityId, 0x85, "", visibleChild | tabStop | 0x200003);
            Item(6, 70, 200, 10, 204, 0x82, "截止时间（年-月-日 时:分，留空不设）", visibleChild);
            Item(6, 82, 200, 15, DueId, 0x81, "", visibleChild | tabStop | 0x80, 0x200);
            Item(6, 101, 200, 10, 206, 0x82, "重复", visibleChild);
            Item(6, 113, 200, 80, RepeatId, 0x85, "", visibleChild | tabStop | 0x200003);
            Item(6, 132, 200, 10, 208, 0x82, "到期提醒方式", visibleChild);
            Item(6, 144, 200, 60, ReminderModeId, 0x85, "", visibleChild | tabStop | 0x200003);
            Item(104, 171, 48, 15, 1, 0x80, "保存", visibleChild | tabStop | 1);
            Item(158, 171, 48, 15, 2, 0x80, "取消", visibleChild | tabStop);
            return stream.ToArray();
        }
        if (mode != DialogMode.Panel)
        {
            bool chooseList = mode == DialogMode.MoveList;
            Item(8, 8, 200, 12, InputLabelId, 0x82, chooseList ? "目标清单" : "清单名称", visibleChild);
            Item(8, 21, 200, (short)(chooseList ? 90 : 16), InputId, (ushort)(chooseList ? 0x85 : 0x81), "",
                visibleChild | tabStop | (chooseList ? 0x200003u : 0x80u), chooseList ? 0u : 0x200u);
            Item(111, 45, 46, 16, 1, 0x80, chooseList ? "移动" : "创建", visibleChild | tabStop | 1);
            Item(162, 45, 46, 16, 2, 0x80, "取消", visibleChild | tabStop);
            return stream.ToArray();
        }
        uint labelStyle = desktop ? 0xDu : 0u; // SS_OWNERDRAW
        uint buttonStyle = desktop ? 0xBu : 0u; // BS_OWNERDRAW
        Item(6, 6, 200, 10, FilterLabelId, 0x82, "筛选待办", visibleChild | labelStyle);
        Item(6, 17, 138, 110, FilterId, 0x85, "", visibleChild | tabStop | 0x200003 | (desktop ? 0x210u : 0u)); // CBS_HASSTRINGS | CBS_OWNERDRAWFIXED
        if (!desktop) Item(152, 17, 54, 15, NewListId, 0x80, "新建清单…", visibleChild | tabStop);
        Item(6, 39, 200, 10, InputLabelId, 0x82, "新建待办", visibleChild | labelStyle);
        Item(6, 50, 200, 15, InputId, 0x81, "", visibleChild | tabStop | 0x80, desktop ? 0u : 0x200u);
        Item(6, 72, 132, 10, ListLabelId, 0x82, "待办清单", visibleChild | labelStyle);
        Item(6, 85, 200, 130, ListId, 0x83, "", visibleChild | tabStop | 0x200000 | 0x0151, desktop ? 0u : 0x200u);
        if (!desktop) Item(102, 68, 38, 15, EditId, 0x80, "编辑…", visibleChild | tabStop);
        if (!desktop) Item(144, 68, 62, 15, MoveId, 0x80, "移到清单…", visibleChild | tabStop);
        Item(6, 199, 200, 15, FoldCompletedId, 0x80, "展开已完成", 0x40000000 | tabStop | buttonStyle);
        if (desktop)
        {
            Item(6, 6, 20, 16, AddId, 0x80, "添加待办", visibleChild | tabStop | buttonStyle);
            Item(6, 6, 90, 16, DesktopTitleId, 0x82, "待办", visibleChild | labelStyle);
            Item(168, 5, 18, 16, DesktopMenuId, 0x80, "待办菜单", visibleChild | tabStop | 0xB);
            Item(188, 5, 18, 16, DesktopCloseId, 0x80, "关闭待办", visibleChild | tabStop | 0xB);
        }
        return stream.ToArray();
    }

    private void Layout()
    {
        if (modern)
        {
            LayoutDesktop();
            return;
        }
        uint dpi = GetDpiForWindow(window);
        int Dip(int value) => (int)((value * dpi + 48) / 96);
        GetClientRect(window, out var rect);
        int width = Math.Max(1, rect.Right - Dip(24));
        const int top = 0;
        int buttonWidth = Dip(100), buttonX = Math.Max(Dip(12), rect.Right - Dip(12) - buttonWidth);
        MoveWindow(GetDlgItem(window, FilterLabelId), Dip(12), Dip(top + 10), width, Dip(18), true);
        MoveWindow(filter, Dip(12), Dip(top + 30), Math.Max(1, width - buttonWidth - Dip(8)), Dip(180), true);
        MoveWindow(GetDlgItem(window, NewListId), buttonX, Dip(top + 30), buttonWidth, Dip(24), true);
        MoveWindow(GetDlgItem(window, InputLabelId), Dip(12), Dip(top + 64), width, Dip(18), true);
        MoveWindow(input, Dip(12), Dip(top + 84), width, Dip(24), true);
        int editX = Math.Max(Dip(12), buttonX - Dip(76));
        MoveWindow(GetDlgItem(window, ListLabelId), Dip(12), Dip(top + 122), Math.Max(1, editX - Dip(12) - Dip(8)), Dip(18), true);
        MoveWindow(edit, editX, Dip(top + 116), Dip(68), Dip(24), true);
        MoveWindow(move, buttonX, Dip(top + 116), buttonWidth, Dip(24), true);
        MoveWindow(list, Dip(12), Dip(top + 146), width, Math.Max(1, rect.Bottom - Dip(top + (showCompletedGroup ? 190 : 158))), true);
        MoveWindow(completedGroup, Dip(12), Math.Max(Dip(top + 146), rect.Bottom - Dip(36)), width, Dip(24), true);
        SendMessageW(list, LbSetItemHeight, 0, Dip(32));
    }

    private void LoadFilters(string? select = null)
    {
        names = [TodoStore.DefaultList, .. store.ListNames().Where(name => name != TodoStore.DefaultList)];
        SendMessageW(filter, CbResetContent, 0, 0);
        foreach (string preset in StandardFilters)
            SendText(filter, CbAddString, 0, preset);
        foreach (string name in names)
            SendText(filter, CbAddString, 0, ListTitle(name));
        int index = Array.IndexOf(names, select);
        SendMessageW(filter, CbSetCurSel, (nuint)(index < 0 ? 0 : StandardFilters.Length + index), 0);
    }

    private static string ListTitle(string name) => name == TodoStore.DefaultList ? "默认清单" :
        name == "默认清单" || StandardFilters.Contains(name) ? $"清单：{name}" : name;

    private (TodoView View, string? Name) Selection()
    {
        int selected = (int)SendMessageW(filter, CbGetCurSel, 0, 0);
        return selected switch
        {
            1 => (TodoView.Today, null),
            2 => (TodoView.Completed, null),
            >= 3 when selected - StandardFilters.Length < names.Length => (TodoView.List, names[selected - StandardFilters.Length]),
            _ => (TodoView.All, null)
        };
    }

    private void Reload(string? selection = null, bool revealSelected = false)
    {
        var (view, name) = Selection();
        bool canFold = display.AutoCollapseCompleted && view != TodoView.Completed;
        IReadOnlyList<TodoItem> refreshed;
        int completed;
        if (canFold && !completedExpanded)
        {
            var folded = store.ReadFolded(view, name, revealSelected ? selection : null);
            (refreshed, completed, completedExpanded) = folded;
        }
        else
        {
            refreshed = store.Read(view, name);
            completed = canFold ? refreshed.Count(item => item.Completed) : 0;
        }
        bool group = completed > 0;
        if (group)
            SetWindowTextW(completedGroup, $"{(completedExpanded ? "收起" : "展开")}已完成（{completed}）");
        if (group != showCompletedGroup)
        {
            showCompletedGroup = group;
            ShowWindow(completedGroup, group ? 8 : 0);
            Layout();
        }
        SendMessageW(list, WmSetRedraw, 0, 0);
        try
        {
            SendMessageW(list, LbResetContent, 0, 0);
            items = refreshed;
            int selected = -1;
            for (int index = 0; index < items.Count; index++)
            {
                TodoItem item = items[index];
                string state = item.Completed ? "已完成" : "未完成";
                string priority = item.Priority switch { 3 => "，高优先级", 2 => "，中优先级", _ => "" };
                string deadline = DeadlineLabel(item, true);
                if (deadline.Length != 0)
                    deadline = $"，{deadline}";
                string repeat = item.Repeat == TodoRepeat.None ? "" : $"，{RepeatNames[(int)item.Repeat]}重复";
                SendText(list, LbAddString, 0, $"{state}{priority}：{item.Content}{deadline}{repeat}");
                if (item.Id == selection)
                    selected = index;
            }
            if (selected >= 0)
                SendMessageW(list, LbSetCurSel, (nuint)selected, 0);
        }
        finally
        {
            SendMessageW(list, WmSetRedraw, 1, 0);
            InvalidateRect(list, 0, true);
        }
        UpdateRowCommands();
    }

    private int SelectedTask() => (int)SendMessageW(list, LbGetCurSel, 0, 0);

    private void UpdateRowCommands()
    {
        bool selected = SelectedTask() >= 0;
        if (modern && desktopBrush != 0)
        {
            nint menu = GetSystemMenu(window, false);
            EnableMenuItem(menu, EditCommand, selected ? 0u : 1u);
            EnableMenuItem(menu, MoveCommand, names.Length > 1 && selected ? 0u : 1u);
        }
        if (!modern)
        {
            EnableWindow(edit, selected);
            EnableWindow(move, names.Length > 1 && selected);
        }
    }

    internal static bool IsOperationError(Exception error) => error is SqliteException or IOException or
        UnauthorizedAccessException or Win32Exception or COMException or InvalidOperationException;

    internal static void ShowError(nint owner, Exception error) => WindowIcon.Message(owner, error.Message, "待办操作失败", 0x10);

    private void Add()
    {
        int length = GetWindowTextLengthW(input);
        if (length == 0)
            return;
        var buffer = new char[length + 1];
        fixed (char* text = buffer)
            length = GetWindowTextW(input, text, buffer.Length);
        string content = new string(buffer, 0, length).Trim();
        if (content.Length == 0)
            return;
        try
        {
            var (view, name) = Selection();
            string id = store.Add(name ?? TodoStore.DefaultList, content);
            if (view is TodoView.Today or TodoView.Completed)
            {
                completedExpanded = false;
                SendMessageW(filter, CbSetCurSel, (nuint)StandardFilters.Length, 0);
            }
            SetWindowTextW(input, "");
            Reload(id);
        }
        catch (Exception error) when (IsOperationError(error)) { ShowError(window, error); }
    }

    private void Toggle(int index)
    {
        if ((uint)index >= (uint)items.Count)
            return;
        try
        {
            TodoItem item = items[index];
            store.SetCompleted(item.Id, !item.Completed);
            Reload(item.Id);
        }
        catch (Exception error) when (IsOperationError(error)) { ShowError(window, error); }
    }

    private bool Draw(in DrawItem item)
    {
        if (item.Control != list)
            return false;
        if (item.Index >= items.Count)
        {
            if (!modern) return false;
            var empty = item.Bounds;
            if (desktopBrush != 0) FillRect(item.Dc, in empty, desktopBrush);
            if ((item.State & 0x10) != 0)
                DrawFocusRect(item.Dc, in empty);
            return true;
        }
        TodoItem row = items[(int)item.Index];
        var bounds = item.Bounds;
        try
        {
            drawingIdle.Mark(window);
            (renderer ??= new()).Draw(item.Dc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom,
                GetDpiForWindow(window), row.Content, row.Completed, (item.State & 1) != 0, row.Priority, DeadlineLabel(row, false), modern);
        }
        catch (Exception error) when (error is COMException or Win32Exception)
        {
            FillRect(item.Dc, in bounds, (nint)6); // COLOR_WINDOW + 1
            string priority = row.Priority switch { 3 => "!! ", 2 => "! ", _ => "" };
            string text = $"{(row.Completed ? "☑" : "☐")} {priority}{row.Content}   {DeadlineLabel(row, false)}";
            DrawTextW(item.Dc, text, text.Length, ref bounds, 0x8824);
        }
        if ((item.State & 0x10) != 0)
            DrawFocusRect(item.Dc, in bounds);
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DialogProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        int userOffset = 2 * IntPtr.Size;
        if (message == WmInitDialog)
        {
            WindowIcon.Apply(hwnd);
            SetWindowLongPtrW(hwnd, userOffset, lParam);
            return 1;
        }
        nint state = GetWindowLongPtrW(hwnd, userOffset);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not TodoPanel { window: not 0 } panel)
            return 0;
        if (panel.placement?.Handle(message, wParam, lParam) == true)
            return 1;
        switch (message)
        {
            case 0x112 when panel.modern && wParam is CreateListCommand or EditCommand or MoveCommand:
                panel.HandleCommand(wParam == CreateListCommand ? NewListId : wParam == EditCommand ? EditId : MoveId, 0);
                return 1;
            case 0x14 when panel.modern && panel.desktopBrush != 0: // WM_ERASEBKGND
                panel.PaintDesktopBackground((nint)wParam);
                return 1;
            case 0x0084 when panel.modern:
                SetWindowLongPtrW(hwnd, 0, panel.DesktopHit(lParam)); // DWLP_MSGRESULT: modeless dialog hit-test result
                return 1;
            case 0x0133 or 0x0134 or 0x0136 or 0x0138 when panel.modern:
                return panel.ColorDesktopControl((nint)wParam);
            case WmClose:
                panel.Dispose();
                return 1;
            case WmSize:
                panel.Layout();
                break;
            case 0x113 when wParam == WidgetDrawingIdle.Timer:
                if (panel.drawingIdle.ShouldRelease(hwnd))
                    panel.ReleaseDrawing();
                return 1;
            case WmDrawItem:
                if (panel.modern && wParam is DesktopMenuId or DesktopCloseId)
                {
                    panel.DrawDesktopAction((int)wParam, in *(DrawItem*)lParam);
                    return 1;
                }
                if (panel.modern && panel.DrawDesktopControl((int)wParam, in *(DrawItem*)lParam)) return 1;
                return panel.Draw(in *(DrawItem*)lParam) ? 1 : 0;
            case 0x111:
                if (panel.modern && wParam == AddId) { panel.Add(); SetFocus(panel.input); return 1; }
                if (panel.modern && wParam == DesktopMenuId) { panel.placement?.ShowMenu(GetDlgItem(hwnd, DesktopMenuId)); return 1; }
                if (panel.modern && wParam == DesktopCloseId) { panel.Dispose(); return 1; }
                if (panel.modern && (int)(wParam & 0xffff) == FilterId && (wParam >> 16) is 1 or 7 or 8)
                    InvalidateRect(panel.filter, 0, false); // selection, opened, or closed dropdown
                panel.HandleCommand((int)wParam & 0xffff, (int)(wParam >> 16));
                return 1;
        }
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ControlProc(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint reference)
    {
        var panel = (TodoPanel)GCHandle.FromIntPtr((nint)reference).Target!;
        if (panel.modern && panel.HandleDesktopControl(hwnd, message, wParam, lParam, out nint paintResult))
            return paintResult;
        if (hwnd == panel.input && message is 0x010D or 0x010E)
            panel.composing = message == 0x010D;
        if (message == 0x104 && panel.placement?.Handle(message, wParam, lParam) == true)
            return 0;
        bool isList = hwnd == panel.list;
        if (message == WmKeyDown && wParam == 9)
        {
            nint next = GetNextDlgTabItem(panel.window, hwnd, GetKeyState(0x10) < 0);
            if (next != 0)
                SetFocus(next);
            return 0;
        }
        if (message == WmChar && (wParam == 9 || (isList && wParam == 32)))
            return 0;
        if (hwnd == panel.input && message == WmChar && wParam == 13)
        {
            panel.Add();
            return 0;
        }
        if (isList && message == WmKeyDown && wParam == 32)
        {
            if ((lParam & (1 << 30)) == 0)
                panel.Toggle((int)SendMessageW(hwnd, LbGetCurSel, 0, 0));
            return 0;
        }
        if (panel.modern && isList && message == 0x7B) // WM_CONTEXTMENU, including Shift+F10
        {
            if (lParam != -1 && GetWindowRect(hwnd, out Rect rect))
            {
                int x = (short)(long)lParam - rect.Left, y = (short)((long)lParam >> 16) - rect.Top;
                int hit = (int)SendMessageW(hwnd, LbItemFromPoint, 0, (y << 16) | (x & 0xffff));
                int index = hit & 0xffff;
                Rect row;
                if ((hit >> 16) == 0 && SendMessageW(hwnd, LbGetItemRect, (nuint)index, (nint)(&row)) != -1 &&
                    y >= row.Top && y < row.Bottom)
                    SendMessageW(hwnd, LbSetCurSel, (nuint)index, 0);
                else
                    SendMessageW(hwnd, LbSetCurSel, unchecked((nuint)(-1)), 0);
                panel.UpdateRowCommands();
            }
            panel.placement?.ShowSystemMenu(lParam);
            return 0;
        }
        if (isList && message == WmKeyDown && wParam == 0x71) // F2
        {
            panel.HandleCommand(EditId, 0);
            return 0;
        }
        if (isList && message == WmLeftButtonUp)
        {
            nint result = DefSubclassProc(hwnd, message, wParam, lParam);
            panel.UpdateRowCommands();
            int hit = (int)SendMessageW(hwnd, LbItemFromPoint, 0, lParam);
            int index = hit & 0xffff;
            int y = (short)((long)lParam >> 16);
            int x = (short)(long)lParam;
            Rect bounds;
            if (x >= 0 && x < (28 * GetDpiForWindow(panel.window) + 48) / 96 &&
                (hit >> 16) == 0 && SendMessageW(hwnd, LbGetItemRect, (nuint)index, (nint)(&bounds)) != -1 &&
                y >= bounds.Top && y < bounds.Bottom)
                panel.Toggle(index);
            return result;
        }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }
}
