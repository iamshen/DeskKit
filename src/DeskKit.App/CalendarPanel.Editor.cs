using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private const string TimeFormat = "yyyy-MM-dd HH:mm";
    private static readonly string[] ReminderKeys = ["toast", "dialog"];
    private static readonly string?[] RepeatKeys = [null, "daily", "weekly", "monthly", "yearly"];
    private static readonly string[] ColorKeys = ["work", "personal", "meeting", "important"];

    private void NewEvent()
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        try
        {
            fixed (byte* template = BuildTemplate(editor: true))
            {
                nint result = DialogBoxIndirectParamW(GetModuleHandleW(null), template, window, &EditorProc, GCHandle.ToIntPtr(self));
                if (result == -1) throw new System.ComponentModel.Win32Exception();
                if (result == 1) SelectDate(selected);
            }
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            WindowIcon.Message(window, error.Message, "新建日程失败", 0x10);
        }
    }

    private static string ReadInput(nint dialog, int id)
    {
        nint field = GetDlgItem(dialog, id);
        char[] buffer = new char[GetWindowTextLengthW(field) + 1];
        fixed (char* ptr = buffer)
            return new string(ptr, 0, GetWindowTextW(field, ptr, buffer.Length)).Trim();
    }

    private static bool TryReadTime(nint dialog, int id, out long seconds)
    {
        seconds = 0;
        if (!DateTime.TryParseExact(ReadInput(dialog, id), TimeFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time) || TimeZoneInfo.Local.IsInvalidTime(time))
            return false;
        try { seconds = new DateTimeOffset(time).ToUnixTimeSeconds(); }
        catch (ArgumentException) { return false; }
        return true;
    }

    private static void FillChoices(nint dialog, int id, string[] choices)
    {
        var field = GetDlgItem(dialog, id);
        foreach (var choice in choices) SendText(field, 0x143, 0, choice);
        SendMessageW(field, 0x14E, 0, 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint EditorProc(nint dialog, uint message, nuint wp, nint lp)
    {
        int offset = 2 * IntPtr.Size;
        if (message == 0x110)
        {
            WindowIcon.Apply(dialog);
            NativeControls.Attach(dialog);
            SetWindowLongPtrW(dialog, offset, lp);
            var owner = (CalendarPanel)GCHandle.FromIntPtr(lp).Target!;
            var start = owner.selected.AddHours(9);
            SetWindowTextW(GetDlgItem(dialog, 201), start.ToString(TimeFormat, CultureInfo.InvariantCulture));
            SetWindowTextW(GetDlgItem(dialog, 202), start.AddHours(1).ToString(TimeFormat, CultureInfo.InvariantCulture));
            SetWindowTextW(GetDlgItem(dialog, 203), "15");
            FillChoices(dialog, 204, ["Windows 通知", "桌面弹窗"]);
            FillChoices(dialog, 205, ["不重复", "每天", "每周", "每月", "每年"]);
            FillChoices(dialog, 206, ["工作", "个人", "会议", "重要"]);
            return 1;
        }
        if (message == 0x10 || (message == 0x111 && wp == 2))
        {
            EndDialog(dialog, 0);
            return 1;
        }
        if (message != 0x111 || wp != 1) return 0;

        nint FieldError(int id, string error)
        {
            SetWindowTextW(GetDlgItem(dialog, 207), error);
            SetFocus(GetDlgItem(dialog, id));
            return 1;
        }
        int Choice(int id) => (int)SendMessageW(GetDlgItem(dialog, id), 0x147, 0, 0);
        string title = ReadInput(dialog, 200);
        if (title.Length == 0) return FieldError(200, "请输入标题。");
        if (!TryReadTime(dialog, 201, out long startAt)) return FieldError(201, "请输入有效的开始时间，格式为 yyyy-MM-dd HH:mm。");
        if (!TryReadTime(dialog, 202, out long endAt)) return FieldError(202, "请输入有效的结束时间，格式为 yyyy-MM-dd HH:mm。");
        if (endAt <= startAt) return FieldError(202, "结束时间必须晚于开始时间。");
        if (!int.TryParse(ReadInput(dialog, 203), out int minutes) || minutes < 0)
            return FieldError(203, "提前量必须是非负整数分钟。");
        int reminder = Choice(204), repeat = Choice(205), color = Choice(206);
        if ((uint)reminder >= ReminderKeys.Length) return FieldError(204, "请选择提醒方式。");
        if ((uint)repeat >= RepeatKeys.Length) return FieldError(205, "请选择重复规则。");
        if ((uint)color >= ColorKeys.Length) return FieldError(206, "请选择分类。");

        try
        {
            var owner = (CalendarPanel)GCHandle.FromIntPtr(GetWindowLongPtrW(dialog, offset)).Target!;
            new CalendarStore(owner.DataDirectory).Add(title, startAt, endAt, minutes,
                ReminderKeys[reminder], RepeatKeys[repeat], ColorKeys[color]);
            EndDialog(dialog, 1);
        }
        catch (Exception error) when (error is ArgumentException || TodoPanel.IsOperationError(error))
        {
            SetWindowTextW(GetDlgItem(dialog, 207), error.Message);
        }
        return 1;
    }

    private string DataDirectory => directory;

    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint data);
    [DllImport("user32")] private static extern bool EndDialog(nint window, nint result);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextLengthW(nint window);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint window, char* buffer, int capacity);
}
