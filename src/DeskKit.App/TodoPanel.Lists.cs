using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class TodoPanel
{
    private sealed class ListPrompt(string[]? choices)
    {
        public string[]? Choices { get; } = choices;
        public string? Selected { get; set; }
    }

    private void HandleCommand(int id, int code)
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        try
        {
            switch (id, code)
            {
                case (FilterId, 1): // CBN_SELCHANGE
                    completedExpanded = false;
                    Reload();
                    break;
                case (FoldCompletedId, 0):
                    completedExpanded = !completedExpanded;
                    Reload();
                    break;
                case (ListId, 1): // LBN_SELCHANGE
                    UpdateRowCommands();
                    break;
                case (NewListId, 0):
                    if (Prompt(null) is string name)
                    {
                        store.CreateList(name);
                        LoadFilters(name);
                        completedExpanded = false;
                        Reload();
                        SetFocus(input);
                    }
                    break;
                case (MoveId, 0):
                    int index = SelectedTask();
                    if ((uint)index >= (uint)items.Count)
                        break;
                    TodoItem item = items[index];
                    string[] others = names.Where(name => name != item.ListName).ToArray();
                    if (others.Length > 0 && Prompt(others) is string target)
                    {
                        store.Move(item.Id, target);
                        Reload(item.Id);
                        SetFocus(list);
                    }
                    break;
                case (EditId, 0):
                    int selected = SelectedTask();
                    if ((uint)selected < (uint)items.Count)
                        EditDetails(items[selected]);
                    break;
            }
        }
        catch (Exception error) when (IsOperationError(error)) { ShowError(window, error); }
    }

    private string? Prompt(string[]? lists)
    {
        var prompt = new ListPrompt(lists);
        GCHandle handle = GCHandle.Alloc(prompt);
        try
        {
            fixed (byte* template = BuildDialogTemplate(lists is null ? DialogMode.NewList : DialogMode.MoveList))
            {
                if (DialogBoxIndirectParamW(GetModuleHandleW(null), template, window, &ListDialogProc, GCHandle.ToIntPtr(handle)) == -1)
                    throw new Win32Exception();
            }
            return prompt.Selected;
        }
        finally { handle.Free(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ListDialogProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        int userOffset = 2 * IntPtr.Size;
        if (message == WmInitDialog)
        {
            WindowIcon.Apply(hwnd);
            NativeControls.Attach(hwnd);
            SetWindowLongPtrW(hwnd, userOffset, lParam);
            var state = (ListPrompt)GCHandle.FromIntPtr(lParam).Target!;
            nint control = GetDlgItem(hwnd, InputId);
            if (state.Choices is { } choices)
            {
                foreach (string name in choices)
                    SendText(control, CbAddString, 0, ListTitle(name));
                SendMessageW(control, CbSetCurSel, 0, 0);
            }
            else
                SendMessageW(control, 0xC5, 64, 0); // EM_LIMITTEXT
            return 1;
        }
        if (message == WmClose || (message == 0x111 && (wParam & 0xffff) == 2))
        {
            EndDialog(hwnd, 0);
            return 1;
        }
        if (message != 0x111 || (wParam & 0xffff) != 1)
            return 0;

        var prompt = (ListPrompt)GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, userOffset)).Target!;
        nint field = GetDlgItem(hwnd, InputId);
        if (prompt.Choices is { } destinations)
        {
            int selected = (int)SendMessageW(field, CbGetCurSel, 0, 0);
            if ((uint)selected >= (uint)destinations.Length)
                return 1;
            prompt.Selected = destinations[selected];
        }
        else
        {
            char* buffer = stackalloc char[65];
            int length = GetWindowTextW(field, buffer, 65);
            string name = new string(buffer, 0, length).Trim();
            if (name.Length == 0 || name is "默认清单" or TodoStore.DefaultList || StandardFilters.Contains(name))
            {
                WindowIcon.Prompt(hwnd, "新建清单", "请填写清单名称", "请避开系统筛选和默认清单的名称。", warning: true);
                SetFocus(field);
                return 1;
            }
            prompt.Selected = name;
        }
        EndDialog(hwnd, 1);
        return 1;
    }
}
