using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Settings;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private const int MilestoneButtonId = 11;
    private const int MilestoneNameId = 201, MilestoneDateId = 202, MilestoneAnnualId = 203, MilestoneErrorId = 204;
    private const int ClearMilestoneId = 3;
    private CalendarMilestone? milestone;

    private void ApplyMilestone(CalendarMilestone? value)
    {
        CalendarMilestone.Save(directory, value);
        milestone = value;
    }

    private string? MilestoneRow()
    {
        if (milestone is null) return null;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var occurrence = milestone.Occurrence(today);
        int days = occurrence.DayNumber - today.DayNumber;
        string kind = milestone.Annual ? "纪念日" : "倒数日";
        string distance = days switch { 0 => "今天", > 0 => $"还有 {days} 天", _ => $"已过去 {-days} 天" };
        return $"{kind}  {milestone.Title}  {occurrence:yyyy-MM-dd}  {distance}";
    }

    private void EditMilestone()
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        using var template = new NativeDialogTemplate("倒数日或纪念日", 246, 104, 9);
        const uint child = 0x50000000, tab = 0x10000;
        template.Item(8, 9, 64, 12, 301, 0x82, "名称", child);
        template.Item(74, 7, 164, 15, MilestoneNameId, 0x81, "", child | tab | 0x80, 0x200);
        template.Item(8, 30, 64, 12, 302, 0x82, "日期（年-月-日）", child);
        template.Item(74, 28, 164, 15, MilestoneDateId, 0x81, "", child | tab | 0x80, 0x200);
        template.Item(74, 48, 164, 16, MilestoneAnnualId, 0x80, "每年重复（纪念日）", child | tab | 3);
        template.Item(8, 66, 230, 13, MilestoneErrorId, 0x82, "", child);
        template.Item(8, 82, 61, 16, ClearMilestoneId, 0x80, "清除卡片", child | tab);
        template.Item(136, 82, 49, 16, 1, 0x80, "保存", child | tab | 1);
        template.Item(189, 82, 49, 16, 2, 0x80, "取消", child | tab);
        fixed (byte* data = template.Bytes())
        {
            nint result = DialogBoxIndirectParamW(GetModuleHandleW(null), data, window, &MilestoneProc, GCHandle.ToIntPtr(self));
            if (result == -1) throw new Win32Exception();
            if (result == 1 && !upcomingExpanded)
                ToggleUpcoming();
            else if (result != 0 && upcomingExpanded)
            {
                CancelUpcomingRows();
                RefreshUpcoming();
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint MilestoneProc(nint dialog, uint message, nuint command, nint state)
    {
        const int Close = 0x10, Command = 0x111, Initialize = 0x110;
        if (message == Close || (message == Command && command == 2))
        {
            EndDialog(dialog, 0);
            return 1;
        }
        if (message == Command && (command >> 16) == 0x300 && // EN_CHANGE
            (ushort)command is MilestoneNameId or MilestoneDateId)
        {
            SetWindowTextW(GetDlgItem(dialog, MilestoneErrorId), "");
            return 1;
        }
        if (message != Initialize && (message != Command || command is not (1 or ClearMilestoneId)))
            return 0;
        int offset = 2 * IntPtr.Size;
        if (message == Initialize)
            SetWindowLongPtrW(dialog, offset, state);
        var panel = (CalendarPanel)GCHandle.FromIntPtr(GetWindowLongPtrW(dialog, offset)).Target!;
        try
        {
            if (message == Initialize)
            {
                WindowIcon.Apply(dialog);
                var milestone = panel.milestone;
                SendMessageW(GetDlgItem(dialog, MilestoneNameId), 0xc5, CalendarMilestone.MaxTitleLength, 0); // EM_SETLIMITTEXT
                SetWindowTextW(GetDlgItem(dialog, MilestoneNameId), milestone?.Title ?? "");
                var date = milestone?.Date ?? DateOnly.FromDateTime(panel.selected);
                SetWindowTextW(GetDlgItem(dialog, MilestoneDateId), date.ToString(CalendarMilestone.DateFormat, CultureInfo.InvariantCulture));
                SendMessageW(GetDlgItem(dialog, MilestoneAnnualId), 0xf1, milestone?.Annual == true ? 1u : 0u, 0);
                EnableWindow(GetDlgItem(dialog, ClearMilestoneId), milestone is not null);
            }
            else if (command == ClearMilestoneId)
            {
                panel.ApplyMilestone(null);
                EndDialog(dialog, ClearMilestoneId);
            }
            else
            {
                nint FieldError(int id, string hint)
                {
                    SetWindowTextW(GetDlgItem(dialog, MilestoneErrorId), hint);
                    nint field = GetDlgItem(dialog, id);
                    SetFocus(field);
                    SendMessageW(field, 0xb1, 0, -1); // EM_SETSEL
                    return 1;
                }

                string name = ReadInput(dialog, MilestoneNameId);
                if (name.Length is 0 or > CalendarMilestone.MaxTitleLength)
                    return FieldError(MilestoneNameId, $"请输入 1～{CalendarMilestone.MaxTitleLength} 个字符的名称。");
                if (!CalendarMilestone.TryReadDate(ReadInput(dialog, MilestoneDateId), out var date))
                    return FieldError(MilestoneDateId, "请输入有效日期，格式为 yyyy-MM-dd。");
                bool annual = SendMessageW(GetDlgItem(dialog, MilestoneAnnualId), 0xf0, 0, 0) == 1;
                panel.ApplyMilestone(new(name, date, annual));
                EndDialog(dialog, 1);
            }
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException || TodoPanel.IsOperationError(error))
        {
            SetWindowTextW(GetDlgItem(dialog, MilestoneErrorId), error.Message);
        }
        return 1;
    }

    [DllImport("user32")] private static extern bool EnableWindow(nint window, bool enabled);
    [DllImport("user32")] private static extern nuint SetTimer(nint window, nuint id, uint milliseconds, nint callback);
    [DllImport("user32")] private static extern bool KillTimer(nint window, nuint id);
}
