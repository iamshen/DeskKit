using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private const int UpcomingToggleId = 8, UpcomingLabelId = 9, UpcomingListId = 10;
    private const short CalendarCollapsedHeight = 313, CalendarExpandedHeight = 388;
    private bool upcomingExpanded;

    private void ToggleUpcoming()
    {
        bool expanded = !upcomingExpanded;
        ResizeView(view, expanded);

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
        if (modern) LayoutDesktopView();
        QueueSurface();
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
        if (GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel desktop && desktop.HandleDesktopControl(hwnd, message))
            return 0;
        if (HandleLayerKey(reference, message, key, lParam))
            return 0;
        if (message == 0x102 && key == 9)
            return 0;
        if (message == 0x100 && key == 13 && GetDlgCtrlID(hwnd) == DailyEggId)
        {
            if ((lParam & (1 << 30)) == 0) SendMessageW(hwnd, 0xF5, 0, 0); // BM_CLICK
            return 0;
        }
        if (message == 0x100 && key == 9 && GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel panel)
        {
            Span<int> order = stackalloc int[16];
            int count = 0;
            order[count++] = 1;
            order[count++] = 2;
            order[count++] = 3;
            order[count++] = ViewId;
            if (!panel.modern) order[count++] = DailyEggId;
            if (panel.VisibleDays > 0) order[count++] = panel.DateFocusId;
            order[count++] = 7;
            if (!panel.modern || panel.dailyHeight > 0) order[count++] = DayListId;
            order[count++] = UpcomingToggleId;
            order[count++] = MilestoneButtonId;
            if (panel.OrganizeDesktop is not null) order[count++] = OrganizeId;
            if (panel.NewNote is not null) order[count++] = NewNoteId;
            if (panel.Search is not null) order[count++] = SearchId;
            if (panel.upcomingExpanded) order[count++] = UpcomingListId;
            if (panel.modern)
            {
                order[count++] = DailyEggId;
                order[count++] = CalendarMenuId;
                order[count++] = CalendarCloseId;
            }
            int current = order[..count].IndexOf(GetDlgCtrlID(hwnd));
            int step = GetKeyState(0x10) < 0 ? -1 : 1;
            SetFocus(GetDlgItem(panel.window, order[(current + count + step) % count]));
            return 0;
        }
        nint result = DefSubclassProc(hwnd, message, key, lParam);
        if (message is 0x100 or 0x101 or 0x115 or 0x20A or 0x202 &&
            GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel owner)
            owner.QueueSurface();
        return result;
    }
}
