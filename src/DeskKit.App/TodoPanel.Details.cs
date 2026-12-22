using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class TodoPanel
{
    private const string DueFormat = "yyyy-MM-dd HH:mm";
    private static readonly string[] RepeatNames = ["不重复", "每天", "工作日", "每周", "每月"];

    private sealed class DetailsPrompt(TodoItem item)
    {
        public TodoItem Item { get; } = item;
        public string Content { get; set; } = item.Content;
        public int Priority { get; set; } = Math.Clamp(item.Priority, 1, 3);
        public DateTimeOffset? DueAt { get; set; } = item.DueAt;
        public TodoRepeat Repeat { get; set; } = item.Repeat;
        public bool ReminderDialog { get; set; } = item.ReminderDialog;
    }

    private static string DeadlineLabel(TodoItem item, bool full)
    {
        if (item.DueAt is not DateTimeOffset due)
            return "";
        string date = due.ToLocalTime().ToString(full ? DueFormat : "MM-dd HH:mm", CultureInfo.InvariantCulture);
        return !item.Completed && due < DateTimeOffset.Now ? $"逾期 {date}" : $"截止 {date}";
    }

    private void EditDetails(TodoItem item)
    {
        var prompt = new DetailsPrompt(item);
        GCHandle handle = GCHandle.Alloc(prompt);
        nint accepted;
        try
        {
            fixed (byte* template = BuildDialogTemplate(DialogMode.Details))
                accepted = DialogBoxIndirectParamW(GetModuleHandleW(null), template, window, &DetailsDialogProc, GCHandle.ToIntPtr(handle));
        }
        finally { handle.Free(); }
        if (accepted == -1)
            throw new Win32Exception();
        if (accepted == 1)
        {
            store.Edit(item.Id, prompt.Content, prompt.Priority, prompt.DueAt, prompt.Repeat, prompt.ReminderDialog);
            Reload(item.Id);
            SetFocus(list);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DetailsDialogProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        int offset = 2 * IntPtr.Size;
        if (message == WmInitDialog)
        {
            WindowIcon.Apply(hwnd);
            NativeControls.Attach(hwnd);
            SetWindowLongPtrW(hwnd, offset, lParam);
            var prompt = (DetailsPrompt)GCHandle.FromIntPtr(lParam).Target!;
            SetWindowTextW(GetDlgItem(hwnd, InputId), prompt.Content);
            SetWindowTextW(GetDlgItem(hwnd, DueId), FormatDue(prompt.DueAt));
            SendText(GetDlgItem(hwnd, DueId), 0x1501, 0, "YYYY-MM-DD HH:mm");
            nint priority = GetDlgItem(hwnd, PriorityId);
            foreach (string name in new[] { "普通", "中", "高" })
                SendText(priority, CbAddString, 0, name);
            SendMessageW(priority, CbSetCurSel, (nuint)(prompt.Priority - 1), 0);
            nint repeat = GetDlgItem(hwnd, RepeatId);
            foreach (string name in RepeatNames)
                SendText(repeat, CbAddString, 0, name);
            SendMessageW(repeat, CbSetCurSel, (nuint)prompt.Repeat, 0);
            nint reminder = GetDlgItem(hwnd, ReminderModeId);
            SendText(reminder, CbAddString, 0, "系统通知");
            SendText(reminder, CbAddString, 0, "弹窗");
            SendMessageW(reminder, CbSetCurSel, prompt.ReminderDialog ? 1u : 0u, 0);
            return 1;
        }
        if (message == WmClose || (message == 0x111 && (wParam & 0xffff) == 2))
        {
            EndDialog(hwnd, 0);
            return 1;
        }
        if (message != 0x111 || (wParam & 0xffff) != 1)
            return 0;

        var state = (DetailsPrompt)GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, offset)).Target!;
        nint input = GetDlgItem(hwnd, InputId), dueInput = GetDlgItem(hwnd, DueId);
        string content = ReadField(input);
        if (content.Length == 0)
        {
            WindowIcon.Prompt(hwnd, "编辑待办", "待办正文不能为空", "请输入正文后保存。", warning: true);
            SetFocus(input);
            return 1;
        }
        string dueText = ReadField(dueInput);
        DateTimeOffset? due = state.Item.DueAt;
        if (dueText.Length == 0)
            due = null;
        else if (dueText != FormatDue(due))
        {
            if (!TryParseDue(dueText, out DateTimeOffset parsed))
            {
                WindowIcon.Prompt(hwnd, "编辑待办", "请检查截止时间", "请填写本地时间，例如 2027-01-18 10:30。", warning: true);
                SetFocus(dueInput);
                return 1;
            }
            due = parsed;
        }
        var recurrence = (TodoRepeat)SendMessageW(GetDlgItem(hwnd, RepeatId), CbGetCurSel, 0, 0);
        if (recurrence != TodoRepeat.None && due is null)
        {
            WindowIcon.Prompt(hwnd, "编辑待办", "请填写截止时间", "周期待办必须设置截止时间。", warning: true);
            SetFocus(dueInput);
            return 1;
        }
        state.Content = content;
        state.DueAt = due;
        state.Repeat = recurrence;
        state.ReminderDialog = SendMessageW(GetDlgItem(hwnd, ReminderModeId), CbGetCurSel, 0, 0) == 1;
        state.Priority = (int)SendMessageW(GetDlgItem(hwnd, PriorityId), CbGetCurSel, 0, 0) + 1;
        EndDialog(hwnd, 1);
        return 1;
    }

    private static string ReadField(nint input)
    {
        var text = new char[GetWindowTextLengthW(input) + 1];
        fixed (char* buffer = text)
            return new string(buffer, 0, GetWindowTextW(input, buffer, text.Length)).Trim();
    }

    private static string FormatDue(DateTimeOffset? due) => due?.ToLocalTime().ToString(DueFormat, CultureInfo.InvariantCulture) ?? "";

    private static bool TryParseDue(string text, out DateTimeOffset result)
    {
        result = default;
        if (!DateTime.TryParseExact(text, DueFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime local) ||
            TimeZoneInfo.Local.IsInvalidTime(local))
            return false;
        try { result = new DateTimeOffset(local); }
        catch (ArgumentException) { return false; }
        return true;
    }
}
