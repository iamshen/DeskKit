using System.ComponentModel;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private enum CalendarView { Week, Month, Agenda }
    private const int ViewId = 12, OrganizeId = 13, NewNoteId = 14, SearchId = 15;
    private CalendarView view = CalendarView.Month;
    private int VisibleDays => view switch { CalendarView.Week => 7, CalendarView.Month => 42, _ => 0 };
    private int DateFocusId => VisibleDays == 0 ? 7 : 100 + (selected - firstCell).Days;
    private static int ViewOffset(CalendarView value) => value switch { CalendarView.Week => -140, CalendarView.Agenda => -182, _ => 0 };

    public Action<nint>? OrganizeDesktop { get; set; }
    public Action<nint>? NewNote { get; set; }
    public Action<nint>? Search { get; set; }
    public Func<IEnumerable<nint>>? OccupiedWindows { get; set; }

    private void InitializeViews()
    {
        view = modern ? CalendarView.Week : CalendarView.Month;
        FillChoices(window, ViewId, ["周", "月", "日程"]);
        SendMessageW(GetDlgItem(window, ViewId), 0x14E, (nuint)view, 0);
        EnableWindow(GetDlgItem(window, OrganizeId), OrganizeDesktop is not null);
        EnableWindow(GetDlgItem(window, NewNoteId), NewNote is not null);
        EnableWindow(GetDlgItem(window, SearchId), Search is not null);
    }

    private void PlaceInitially()
    {
        if (placement is { HasSavedCoordinates: false } && OccupiedWindows is not null && GetWindowRect(window, out var bounds))
            placement.TryResize(bounds.Bottom - bounds.Top, OccupiedWindows(), avoidOverlap: true);
    }

    private DateTime StepDate(int direction) => view switch
    {
        CalendarView.Week => selected.AddDays(direction * 7),
        CalendarView.Agenda => selected.AddDays(direction),
        _ => selected.AddMonths(direction)
    };

    private void ChangeView()
    {
        var next = (CalendarView)SendMessageW(GetDlgItem(window, ViewId), 0x147, 0, 0);
        if (next == view || next is < CalendarView.Week or > CalendarView.Agenda) return;
        try { ResizeView(next, upcomingExpanded); }
        catch
        {
            SendMessageW(GetDlgItem(window, ViewId), 0x14E, (nuint)view, 0);
            throw;
        }
        view = next;
        SetWindowTextW(GetDlgItem(window, 1), view switch { CalendarView.Week => "上周", CalendarView.Agenda => "前一天", _ => "上个月" });
        SetWindowTextW(GetDlgItem(window, 2), view switch { CalendarView.Week => "下周", CalendarView.Agenda => "后一天", _ => "下个月" });
        int show = VisibleDays > 0 ? 8 : 0;
        for (int i = 20; i < 27; i++) ShowWindow(GetDlgItem(window, i), show);
        for (int i = 0; i < 42; i++) ShowWindow(GetDlgItem(window, 100 + i), i < VisibleDays ? 8 : 0);
        if (modern)
        {
            LayoutDesktopView();
            SelectDate(selected, refreshGrid: true);
            return;
        }
        int offset = ViewOffset(view);
        MoveControl(7, 193, 205 + offset, 52, 16);
        MoveControl(5, 5, 209 + offset, 178, 12);
        MoveControl(DayListId, 5, 223 + offset, 240, 39);
        MoveControl(UpcomingToggleId, 5, 269 + offset, 128, 16);
        MoveControl(MilestoneButtonId, 138, 269 + offset, 107, 16);
        MoveControl(OrganizeId, 5, 291 + offset, 76, 16);
        MoveControl(NewNoteId, 87, 291 + offset, 76, 16);
        MoveControl(SearchId, 169, 291 + offset, 76, 16);
        MoveControl(UpcomingLabelId, 5, 313 + offset, 240, 12);
        MoveControl(UpcomingListId, 5, 327 + offset, 240, 54);
        SelectDate(selected, refreshGrid: true);
    }

    private void MoveControl(int id, int x, int y, int width, int height)
    {
        var bounds = new Rect { Left = x, Top = y, Right = x + width, Bottom = y + height };
        if (!MapDialogRect(window, ref bounds) || !SetWindowPos(GetDlgItem(window, id), 0,
            bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, 0x14))
            throw new Win32Exception();
    }

    private void ResizeView(CalendarView next, bool expanded)
    {
        if (modern)
        {
            int desired = DesktopHeight(next, expanded);
            if (!placement!.TryResize(desired, OccupiedWindows?.Invoke() ?? [], avoidOverlap: next == CalendarView.Month || expanded))
                throw new InvalidOperationException("当前工作区没有足够空间展开日历，请先移动其他组件。");
            return;
        }
        var requested = new Rect { Bottom = (expanded ? CalendarExpandedHeight : CalendarCollapsedHeight) + ViewOffset(next) };
        if (!MapDialogRect(window, ref requested) || !GetWindowRect(window, out var outer) || !GetClientRect(window, out var inner))
            throw new Win32Exception();
        int height = requested.Bottom + outer.Bottom - outer.Top - inner.Bottom;
        if (!placement!.TryResize(height, OccupiedWindows?.Invoke() ?? [], avoidOverlap: height > outer.Bottom - outer.Top))
            throw new InvalidOperationException("当前工作区没有足够空间展开日历，请先移动其他组件。");
    }

}
