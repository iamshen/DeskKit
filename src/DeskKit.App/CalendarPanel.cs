using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;
using DeskKit.Core.Settings;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel(string directory, bool desktopHosted = false, bool desktopAppearance = false) : IDisposable
{
    private readonly bool hosted = desktopHosted;
    private readonly bool modern = desktopHosted || desktopAppearance;
    private const nuint DayTimer = 0xD401;
    private WidgetPanelWindow? placement;
    private GCHandle self;
    private nint window;
    private CalendarCellRenderer? renderer;
    private WidgetDrawingIdle drawingIdle;
    private DateTime selected;
    private DateTime firstCell;
    private DateTime displayedToday;
    private CalendarDisplay display;
    private CalendarDisplay displayedOptions;
    public void ApplyDisplay(CalendarDisplay settings)
    {
        display = settings;
        if (window != 0) SelectDate(selected);
    }

    private string Lunar(DateTime date) => display.Lunar ? MonthCalendar.LunarLabel(date) : "";
    private string DateSubtitle(DateTime date)
    {
        if (!display.Lunar) return "";
        string term = SolarTerms.Name(date);
        return term.Length == 0 ? MonthCalendar.LunarLabel(date) : term;
    }

    private string Holiday(DateTime date) => display.Holidays ? HolidaySchedule.Mark(date) : "";

    private DesktopWidgetVisibility desktopVisibility;
    public void SetDesktopVisible(bool show) => desktopVisibility.Apply(window, show);

    public void Show(nint owner)
    {
        if (window == 0)
        {
            self = GCHandle.Alloc(this);
            try
            {
                fixed (byte* template = BuildTemplate(desktop: modern))
                    window = CreateDialogIndirectParamW(GetModuleHandleW(null), template, 0, &DialogProc, GCHandle.ToIntPtr(self));
                if (window == 0) throw new Win32Exception();
                for (int i = 100; i < 142; i++)
                    if (!SetWindowSubclass(GetDlgItem(window, i), &DateKeyProc, 1, GCHandle.ToIntPtr(self)))
                        throw new Win32Exception();
                foreach (int id in new[] { 1, 2, 3, ViewId, DailyEggId, 6, 7, UpcomingToggleId, UpcomingListId, MilestoneButtonId, OrganizeId, NewNoteId, SearchId })
                    if (!SetWindowSubclass(GetDlgItem(window, id), &FooterKeyProc, 1, GCHandle.ToIntPtr(self)))
                        throw new Win32Exception();
                ActionHint.Attach(GetDlgItem(window, DailyEggId));
                display = CalendarDisplay.Read(directory);
                milestone = CalendarMilestone.Read(directory);
                InitializeViews();
                SelectDate(DateTime.Today);
                ScheduleDayRefresh();
                placement = new(window, directory, "calendar_window", "月历", hosted);
                placement.Initialize();
                if (modern) InitializeDesktopSurface();
                else
                {
                    NativeControls.Attach(window, emphasizeDefault: false);
                    NativeControls.AttachRows(GetDlgItem(window, DayListId));
                    NativeControls.AttachRows(GetDlgItem(window, UpcomingListId));
                }
                PlaceInitially();
            }
            catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
            {
                Dispose();
                WindowIcon.Message(owner, error.Message, "打开月历失败", 0x10);
                return;
            }
        }
        desktopVisibility = default;
        ShowWindow(window, 5);
        placement?.AfterShow();
        SetForegroundWindow(window);
        SetFocus(GetDlgItem(window, DateFocusId));
        QueueSurface();
    }

    public void ClockChanged()
    {
        if (window != 0) SendMessageW(window, 0x113, DayTimer, 0);
    }

    public void RefreshPosition() => placement?.DisplayChanged();

    public void ThemeChanged()
    {
        if (window == 0) return;
        renderer?.InvalidatePalette();
        QueueSurface();
        for (int id = 100; id < 142; id++)
            InvalidateRect(GetDlgItem(window, id), 0, false);
    }

    internal nint WidgetWindow => window;
    public bool HasDraft => !WidgetLiveSync.WindowEnabled(window);
    public void Reload()
    {
        if (window != 0) SelectDate(selected);
    }

    public void Dispose()
    {
        if (window != 0) DailyEggCard.Close();
        surfaceReady = surfacePending = false;
        placement?.Dispose();
        placement = null;
        StopListUpdates();
        var hwnd = window;
        window = 0;
        if (hwnd != 0) DestroyWindow(hwnd);
        drawingIdle = default;
        firstCell = default;
        if (self.IsAllocated) self.Free();
        ReleaseDrawing();
        upcomingExpanded = false;
        dailyCount = dailyHeight = 0;
        milestone = null;
    }

    private void ReleaseDrawing()
    {
        renderer?.Dispose();
        renderer = null;
        surface?.Dispose();
        surface = null;
    }

    private void ScheduleDayRefresh()
    {
        KillTimer(window, DayTimer);
        var now = DateTimeOffset.Now;
        var midnight = new DateTimeOffset(now.Date.AddDays(1));
        uint delay = (uint)Math.Max(1, Math.Ceiling((midnight - now).TotalMilliseconds));
        SetTimer(window, DayTimer, delay, 0);
    }

    private void SelectDate(DateTime date, bool refreshGrid = false)
    {
        if (date.Year is < 2 or > 9998) return;
        if (!modern) UpdateDateGrid(date, DateTime.Today, refreshGrid);
        string dayTitle = $"{date:M月d日}日程";
        IReadOnlyList<CalendarEvent> events;
        try
        {
            events = new CalendarStore(directory).List(new DateTimeOffset(date).ToUnixTimeSeconds(),
                new DateTimeOffset(date.AddDays(1)).ToUnixTimeSeconds());
        }
        catch
        {
            if (!modern)
            {
                CancelDailyRows();
                SendMessageW(GetDlgItem(window, DayListId), ResetRows, 0, 0);
                SetWindowTextW(GetDlgItem(window, 5), dayTitle);
            }
            throw;
        }
        if (modern)
        {
            ResizeDailyList(events.Count);
            UpdateDateGrid(date, DateTime.Today, refreshGrid);
        }
        UpdateList(DayListId, 5, dayTitle, events.Count,
            events.Select(static item => new CalendarRow(RowKind.Day, item.StartAt, item.EndAt, item.Title)));
        if (upcomingExpanded)
            RefreshUpcoming();
        QueueSurface();
    }

    private void UpdateDateGrid(DateTime date, DateTime today, bool refreshGrid)
    {
        DateTime previous = selected;
        DateTime first = view == CalendarView.Week ? date.AddDays(-((int)date.DayOfWeek + 6) % 7) : MonthCalendar.FirstCell(date);
        bool rebuild = refreshGrid || firstCell != first || displayedOptions != display;
        selected = date;
        firstCell = first;

        if (rebuild)
        {
            for (int i = 0; i < VisibleDays; i++)
                UpdateDateCell(first.AddDays(i), today);
        }
        else
        {
            if (previous != date)
            {
                UpdateDateCell(previous, today);
                UpdateDateCell(date, today);
            }
            if (displayedToday != today)
            {
                UpdateDateCell(displayedToday, today);
                UpdateDateCell(today, today);
            }
        }
        displayedToday = today;
        displayedOptions = display;
        if (rebuild || previous.Month != date.Month || previous.Year != date.Year || view == CalendarView.Agenda && previous != date)
            SetWindowTextW(GetDlgItem(window, 4), view == CalendarView.Agenda ? date.ToString("yyyy/M/d") : date.ToString("yyyy年M月"));
    }

    private void UpdateDateCell(DateTime day, DateTime today)
    {
        int index = (day - firstCell).Days;
        if ((uint)index >= VisibleDays)
            return;

        string suffix = day == today ? " 今天" : "";
        if (day == selected) suffix += " 已选择";
        suffix += Holiday(day) switch { "休" => " 放假休息", "班" => " 调休上班", _ => "" };
        string term = display.Lunar ? SolarTerms.Name(day) : "";
        if (term.Length != 0) suffix += " " + term;
        nint button = GetDlgItem(window, 100 + index);
        SetWindowTextW(button, $"{day:yyyy-MM-dd} {Lunar(day)}{suffix}");
        InvalidateRect(button, 0, false);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DateKeyProc(nint hwnd, uint message, nuint key, nint lParam, nuint id, nuint reference)
    {
        if (GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel desktop && desktop.HandleDesktopControl(hwnd, message))
            return 0;
        if (HandleLayerKey(reference, message, key, lParam))
            return 0;
        if (message == 0x102 && key == 9)
            return 0;
        if ((message == 0x203 || (message == 0x100 && key == 13)) &&
            GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel editorOwner)
        {
            editorOwner.NewEvent();
            return 0;
        }
        if (message == 0x100 && GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel panel)
        {
            if (key == 9)
            {
                int previous = panel.modern ? ViewId : DailyEggId;
                SetFocus(GetDlgItem(panel.window, GetKeyState(0x10) < 0 ? previous : 7));
                return 0;
            }
            DateTime date = panel.selected;
            DateTime? next = key switch
            {
                0x25 => date.AddDays(-1), 0x27 => date.AddDays(1),
                0x26 => date.AddDays(-7), 0x28 => date.AddDays(7),
                0x21 => panel.StepDate(-1), 0x22 => panel.StepDate(1),
                0x24 => DateTime.Today, _ => null
            };
            if (next.HasValue)
            {
                try
                {
                    panel.SelectDate(next.Value);
                    SetFocus(GetDlgItem(panel.window, panel.DateFocusId));
                }
                catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
                {
                    WindowIcon.Message(panel.window, error.Message, "月历操作失败", 0x10);
                }
                return 0;
            }
        }
        return DefSubclassProc(hwnd, message, key, lParam);
    }

    private static bool HandleLayerKey(nuint reference, uint message, nuint key, nint parameter) =>
        message == 0x104 && GCHandle.FromIntPtr((nint)reference).Target is CalendarPanel panel &&
        panel.placement?.Handle(message, key, parameter) == true;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DialogProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        int offset = 2 * IntPtr.Size;
        if (message == 0x110)
        {
            WindowIcon.Apply(hwnd);
            SetWindowLongPtrW(hwnd, offset, lParam);
            return 1;
        }
        var state = GetWindowLongPtrW(hwnd, offset);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not CalendarPanel { window: not 0 } panel) return 0;
        if (panel.placement?.Handle(message, wParam, lParam) == true) return 1;
        try
        {
            switch (message)
            {
                case SurfaceMessage:
                    panel.surfacePending = false;
                    panel.PresentSurface();
                    return 1;
                case 0x000F when panel.modern:
                    SkipPaint(hwnd);
                    panel.QueueSurface();
                    return 1;
                case 0x0201 when panel.modern:
                    panel.MoveDesktopPanel(lParam);
                    return 1;
                case 0x10: panel.Dispose(); return 1;
                case 0x111 when (ushort)wParam == ViewId && wParam >> 16 == 1:
                    panel.ChangeView();
                    return 1;
                case 0x111 when (wParam >> 16) == 0:
                    int id = (ushort)wParam;
                    if (id == 1 && panel.selected.Year > 1) panel.SelectDate(panel.StepDate(-1));
                    else if (id == 2 && panel.selected.Year < 9999) panel.SelectDate(panel.StepDate(1));
                    else if (id == 3) panel.SelectDate(DateTime.Today);
                    else if (id == 7) panel.NewEvent();
                    else if (id == UpcomingToggleId) panel.ToggleUpcoming();
                    else if (id == MilestoneButtonId) panel.EditMilestone();
                    else if (id == OrganizeId) panel.OrganizeDesktop?.Invoke(hwnd);
                    else if (id == NewNoteId) panel.NewNote?.Invoke(hwnd);
                    else if (id == SearchId) panel.Search?.Invoke(hwnd);
                    else if (id == DailyEggId) DailyEgg.Open(hwnd);
                    else if (id == CalendarCloseId) panel.Dispose();
                    else if (id == CalendarMenuId) panel.placement?.ShowMenu(GetDlgItem(hwnd, CalendarMenuId));
                    else if (id is >= 100 and < 142) panel.SelectDate(panel.firstCell.AddDays(id - 100));
                    return 1;
                case 0x113 when wParam == ListRefreshTimer:
                    panel.FillPendingLists();
                    panel.QueueSurface();
                    return 1;
                case 0x113 when wParam == ClockTimer:
                    panel.UpdateClock(minuteTick: true);
                    return 1;
                case 0x113 when wParam == WidgetDrawingIdle.Timer:
                    if (panel.drawingIdle.ShouldRelease(hwnd) && (panel.renderer is not null || panel.surface is not null))
                    {
                        panel.ReleaseDrawing();
                        IdleMemory.OptimizeDefaultHeap();
                    }
                    return 1;
                case 0x001E when !panel.hosted: // The normal host forwards the system broadcast via its tray.
                case 0x113 when wParam == DayTimer:
                    panel.ScheduleDayRefresh();
                    if (panel.modern) panel.UpdateClock();
                    panel.SelectDate(panel.selected, refreshGrid: true);
                    return 1;
                case 0x2B:
                    if (panel.modern) return 1;
                    var item = (DrawItem*)lParam;
                    if (item->Id == DailyEggId)
                    {
                        panel.drawingIdle.Mark(hwnd);
                        (panel.renderer ??= new()).DrawGift(item->Dc, item->Bounds.Right, item->Bounds.Bottom,
                            GetDpiForWindow(hwnd), (item->State & 1) != 0);
                        if ((item->State & 0x10) != 0) DrawFocusRect(item->Dc, in item->Bounds);
                        return 1;
                    }
                    if (item->Id < 100 || item->Id >= 100 + panel.VisibleDays) return 0;
                    var date = panel.firstCell.AddDays(item->Id - 100);
                    panel.drawingIdle.Mark(hwnd);
                    (panel.renderer ??= new()).Draw(item->Dc, item->Bounds.Right, item->Bounds.Bottom, GetDpiForWindow(hwnd),
                        date.Day.ToString(), panel.DateSubtitle(date), date == DateTime.Today,
                        date == panel.selected, date.Month != panel.selected.Month, panel.Holiday(date));
                    if ((item->State & 0x10) != 0) DrawFocusRect(item->Dc, in item->Bounds);
                    return 1;
            }
        }
        catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
        {
            if (message != 0x2B) WindowIcon.Message(hwnd, error.Message, "月历操作失败", 0x10);
        }
        return 0;
    }
}
