using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.App;

internal sealed class TodoPanelSession(string dataDirectory) : IDisposable
{
    private TodoPanel? panel;

    public void Show(nint owner) => ShowItem(owner, null);

    public void ShowItem(nint owner, string? selectedId)
    {
        try
        {
            panel ??= new TodoPanel(owner, new TodoStore(dataDirectory), () => panel = null);
            panel.Show(selectedId);
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            TodoPanel.ShowError(owner, error);
        }
    }

    public void Dispose() => panel?.Dispose();
}

internal sealed unsafe partial class TodoPanel : IDisposable
{
    private const int InputLabelId = 101, InputId = 102, ListLabelId = 103, ListId = 104;
    private const uint WmClose = 0x10, WmSize = 0x05, WmDrawItem = 0x2B, WmInitDialog = 0x110;
    private const uint WmSetRedraw = 0x0B, WmKeyDown = 0x100, WmChar = 0x102, WmLeftButtonUp = 0x202;
    private const uint LbAddString = 0x180, LbResetContent = 0x184, LbSetCurSel = 0x186, LbGetCurSel = 0x188;
    private const uint LbGetItemRect = 0x198, LbSetItemHeight = 0x1A0, LbItemFromPoint = 0x1A9;
    private readonly TodoStore store;
    private readonly Action closed;
    private readonly TodoRowRenderer renderer = new();
    private GCHandle self;
    private nint window, input, list;
    private IReadOnlyList<TodoItem> items = [];

    public TodoPanel(nint owner, TodoStore store, Action closed)
    {
        this.store = store;
        this.closed = closed;
        self = GCHandle.Alloc(this);
        try
        {
            fixed (byte* template = BuildDialogTemplate())
                window = CreateDialogIndirectParamW(GetModuleHandleW(null), template, owner, &DialogProc, GCHandle.ToIntPtr(self));
            if (window == 0)
                throw new Win32Exception();
            input = GetDlgItem(window, InputId);
            list = GetDlgItem(window, ListId);
            nint state = GCHandle.ToIntPtr(self);
            if (!SetWindowSubclass(input, &ControlProc, 1, state) || !SetWindowSubclass(list, &ControlProc, 1, state))
                throw new Win32Exception();
            SendText(input, 0x1501, 0, "输入后按 Enter"); // EM_SETCUEBANNER
            Layout();
            Reload();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Show(string? selectedId)
    {
        if (selectedId is not null)
            Reload(selectedId);
        ShowWindow(window, 5);
        SetForegroundWindow(window);
        SetFocus(selectedId is null ? input : list);
    }

    public void Dispose()
    {
        if (!self.IsAllocated)
            return;
        nint hwnd = window;
        window = 0;
        if (hwnd != 0)
            DestroyWindow(hwnd);
        renderer.Dispose();
        self.Free();
        closed();
    }

    private static byte[] BuildDialogTemplate()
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
            writer.Write(style);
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

        writer.Write(0x80CC0840u); // Popup, caption, system menu, resizable frame, centered, dialog font.
        writer.Write(0x80u); // WS_EX_TOOLWINDOW
        writer.Write((ushort)4);
        writer.Write(0); // x/y
        writer.Write((short)216);
        writer.Write((short)190);
        writer.Write(0); // No menu or custom class.
        Text("待办");
        writer.Write((ushort)9);
        Text("Segoe UI");
        Item(6, 6, 200, 10, InputLabelId, 0x82, "新建待办", visibleChild);
        Item(6, 17, 200, 15, InputId, 0x81, "", visibleChild | tabStop | 0x80, 0x200);
        Item(6, 39, 200, 10, ListLabelId, 0x82, "待办清单", visibleChild);
        Item(6, 50, 200, 132, ListId, 0x83, "", visibleChild | tabStop | 0x200000 | 0x0151, 0x200);
        return stream.ToArray();
    }

    private void Layout()
    {
        uint dpi = GetDpiForWindow(window);
        int Dip(int value) => (int)((value * dpi + 48) / 96);
        GetClientRect(window, out var rect);
        int width = Math.Max(1, rect.Right - Dip(24));
        MoveWindow(GetDlgItem(window, InputLabelId), Dip(12), Dip(10), width, Dip(18), true);
        MoveWindow(input, Dip(12), Dip(30), width, Dip(24), true);
        MoveWindow(GetDlgItem(window, ListLabelId), Dip(12), Dip(64), width, Dip(18), true);
        MoveWindow(list, Dip(12), Dip(84), width, Math.Max(1, rect.Bottom - Dip(96)), true);
        SendMessageW(list, LbSetItemHeight, 0, Dip(32));
    }

    private void Reload(string? selection = null)
    {
        var refreshed = store.List(TodoStore.DefaultList);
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
                SendText(list, LbAddString, 0, $"{state}{priority}：{item.Content}");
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
    }

    internal static bool IsOperationError(Exception error) => error is SqliteException or IOException or
        UnauthorizedAccessException or Win32Exception or COMException or InvalidOperationException;

    internal static void ShowError(nint owner, Exception error) => MessageBoxW(owner, error.Message, "待办操作失败", 0x10);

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
            store.Add(TodoStore.DefaultList, content);
            SetWindowTextW(input, "");
            Reload();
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
        if (item.Control != list || item.Index >= items.Count)
            return false;
        TodoItem row = items[(int)item.Index];
        var bounds = item.Bounds;
        try
        {
            renderer.Draw(item.Dc, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom,
                GetDpiForWindow(window), row.Content, row.Completed, (item.State & 1) != 0, row.Priority);
        }
        catch (Exception error) when (error is COMException or Win32Exception)
        {
            FillRect(item.Dc, in bounds, (nint)6); // COLOR_WINDOW + 1
            string text = row.Completed ? $"☑ {row.Content}" : $"☐ {row.Content}";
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
            SetWindowLongPtrW(hwnd, userOffset, lParam);
            return 1;
        }
        nint state = GetWindowLongPtrW(hwnd, userOffset);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not TodoPanel { window: not 0 } panel)
            return 0;
        switch (message)
        {
            case WmClose:
                panel.Dispose();
                return 1;
            case WmSize:
                panel.Layout();
                break;
            case WmDrawItem:
                return panel.Draw(in *(DrawItem*)lParam) ? 1 : 0;
        }
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ControlProc(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint reference)
    {
        var panel = (TodoPanel)GCHandle.FromIntPtr((nint)reference).Target!;
        bool isInput = hwnd == panel.input;
        if (message == WmKeyDown && wParam == 9)
        {
            SetFocus(isInput ? panel.list : panel.input);
            return 0;
        }
        if (message == WmChar && (wParam == 9 || (!isInput && wParam == 32)))
            return 0;
        if (isInput && message == WmChar && wParam == 13)
        {
            panel.Add();
            return 0;
        }
        if (!isInput && message == WmKeyDown && wParam == 32)
        {
            if ((lParam & (1 << 30)) == 0)
                panel.Toggle((int)SendMessageW(hwnd, LbGetCurSel, 0, 0));
            return 0;
        }
        if (!isInput && message == WmLeftButtonUp)
        {
            nint result = DefSubclassProc(hwnd, message, wParam, lParam);
            int hit = (int)SendMessageW(hwnd, LbItemFromPoint, 0, lParam);
            int index = hit & 0xffff;
            int y = (short)((long)lParam >> 16);
            Rect bounds;
            if ((hit >> 16) == 0 && SendMessageW(hwnd, LbGetItemRect, (nuint)index, (nint)(&bounds)) != -1 &&
                y >= bounds.Top && y < bounds.Bottom)
                panel.Toggle(index);
            return result;
        }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }
}
