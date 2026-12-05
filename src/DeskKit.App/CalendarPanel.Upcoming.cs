using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private const int UpcomingToggleId = 8, UpcomingLabelId = 9, UpcomingListId = 10;
    private const short CalendarCollapsedHeight = 291, CalendarExpandedHeight = 366;
    private bool upcomingExpanded;

    private void ToggleUpcoming()
    {
        bool expanded = !upcomingExpanded;
        var requested = new Rect { Bottom = expanded ? CalendarExpandedHeight : CalendarCollapsedHeight };
        if (!MapDialogRect(window, ref requested) || !GetWindowRect(window, out var outer) || !GetClientRect(window, out var inner))
            throw new Win32Exception();
        int frame = outer.Bottom - outer.Top - inner.Bottom;
        if (!SetWindowPos(window, 0, 0, 0, outer.Right - outer.Left, requested.Bottom + frame, 0x16))
            throw new Win32Exception();

        upcomingExpanded = expanded;
        ShowWindow(GetDlgItem(window, UpcomingLabelId), expanded ? 8 : 0);
        nint list = GetDlgItem(window, UpcomingListId);
        ShowWindow(list, expanded ? 8 : 0);
        if (!expanded)
        {
            CancelUpcomingRows();
            SendMessageW(list, ResetRows, 0, 0);
            SetWindowTextW(GetDlgItem(window, UpcomingLabelId), UpcomingTitle);
        }
        SetWindowTextW(GetDlgItem(window, UpcomingToggleId), expanded ? "收起近期日程和待办" : "展开近期日程和待办");
        if (expanded)
            RefreshUpcoming();
    }

    private void RefreshUpcoming()
    {
        if (upcomingRows is not null)
        {
            refreshAfterUpcoming = true;
            return;
        }

        long start = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long end = new DateTimeOffset(DateTime.Today.AddDays(7)).ToUnixTimeSeconds();
        var calendar = new CalendarStore(directory).List(start, end);
        var todos = new TodoStore(directory).Upcoming(start, end);
        string? mark = MilestoneRow();
        UpdateList(UpcomingListId, UpcomingLabelId, UpcomingTitle, calendar.Count + todos.Count + (mark is null ? 0 : 1),
            OrderedRows(calendar, todos, mark));
    }

    private static IEnumerable<CalendarRow> OrderedRows(IReadOnlyList<CalendarEvent> calendar,
        IReadOnlyList<(long DueAt, string Content)> todos, string? mark)
    {
        if (mark is not null)
            yield return new(RowKind.Milestone, 0, 0, mark);
        int eventIndex = 0, todoIndex = 0;
        while (eventIndex < calendar.Count || todoIndex < todos.Count)
        {
            if (todoIndex == todos.Count ||
                (eventIndex < calendar.Count && calendar[eventIndex].StartAt <= todos[todoIndex].DueAt))
            {
                var item = calendar[eventIndex++];
                yield return new(RowKind.Event, item.StartAt, 0, item.Title);
            }
            else
            {
                var item = todos[todoIndex++];
                yield return new(RowKind.Todo, item.DueAt, 0, item.Content);
            }
        }
    }

    private static DateTimeOffset LocalTime(long time) => DateTimeOffset.FromUnixTimeSeconds(time).ToLocalTime();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint FooterKeyProc(nint hwnd, uint message, nuint key, nint lParam, nuint id, nuint reference)
    {
        if (HandleLayerKey(reference, message, key, lParam))
            return 0;
        if (message == 0x102 && key == 9)
            return 0;
        if (message == 0x100 && key == 9 && GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel panel)
        {
            int date = 100 + (panel.selected - panel.firstCell).Days;
            bool back = GetKeyState(0x10) < 0;
            int next = (GetDlgCtrlID(hwnd), back) switch
            {
                (1, true) => panel.upcomingExpanded ? UpcomingListId : MilestoneButtonId,
                (1, false) => 2,
                (2, true) => 1,
                (2, false) => 3,
                (3, true) => 2,
                (3, false) => date,
                (7, true) => date,
                (7, false) => 6,
                (6, true) => 7,
                (6, false) => UpcomingToggleId,
                (UpcomingToggleId, true) => 6,
                (UpcomingToggleId, false) => MilestoneButtonId,
                (MilestoneButtonId, true) => UpcomingToggleId,
                (MilestoneButtonId, false) when panel.upcomingExpanded => UpcomingListId,
                (UpcomingListId, true) => MilestoneButtonId,
                _ => 1
            };
            SetFocus(GetDlgItem(panel.window, next));
            return 0;
        }
        return DefSubclassProc(hwnd, message, key, lParam);
    }
}
