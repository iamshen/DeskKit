using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;
using DeskKit.Core.Settings;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel(string directory, bool desktopHosted = false) : IDisposable
{
    private readonly bool hosted = desktopHosted;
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
                fixed (byte* template = BuildTemplate())
                    window = CreateDialogIndirectParamW(GetModuleHandleW(null), template, 0, &DialogProc, GCHandle.ToIntPtr(self));
                if (window == 0) throw new Win32Exception();
                for (int i = 100; i < 142; i++)
                    if (!SetWindowSubclass(GetDlgItem(window, i), &DateKeyProc, 1, GCHandle.ToIntPtr(self)))
                        throw new Win32Exception();
                foreach (int id in new[] { 1, 2, 3, 6, 7, UpcomingToggleId, UpcomingListId, MilestoneButtonId })
                    if (!SetWindowSubclass(GetDlgItem(window, id), &FooterKeyProc, 1, GCHandle.ToIntPtr(self)))
                        throw new Win32Exception();
                display = CalendarDisplay.Read(directory);
                milestone = CalendarMilestone.Read(directory);
                SelectDate(DateTime.Today);
                ScheduleDayRefresh();
                placement = new(window, directory, "calendar_window", "月历", hosted);
                placement.Initialize();
            }
            catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
            {
                Dispose();
                MessageBoxW(owner, error.Message, "打开月历失败", 0x10);
                return;
            }
        }
        desktopVisibility = default;
        ShowWindow(window, 5);
        placement?.AfterShow();
        SetForegroundWindow(window);
        SetFocus(GetDlgItem(window, 100 + (selected - firstCell).Days));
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
        milestone = null;
    }

    private void ReleaseDrawing()
    {
        renderer?.Dispose();
        renderer = null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HeapOptimizeInfo
    {
        internal uint Version;
        internal uint Flags;
    }

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern nint GetProcessHeap();

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern int HeapSetInformation(nint heap, int kind, HeapOptimizeInfo* info, nuint size);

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
        UpdateDateGrid(date, DateTime.Today, refreshGrid);
        string dayTitle = $"{date:M月d日}日程";
        IReadOnlyList<CalendarEvent> events;
        try
        {
            events = new CalendarStore(directory).List(new DateTimeOffset(date).ToUnixTimeSeconds(),
                new DateTimeOffset(date.AddDays(1)).ToUnixTimeSeconds());
        }
        catch
        {
            CancelDailyRows();
            SendMessageW(GetDlgItem(window, DayListId), ResetRows, 0, 0);
            SetWindowTextW(GetDlgItem(window, 5), dayTitle);
            throw;
        }
        UpdateList(DayListId, 5, dayTitle, events.Count,
            events.Select(static item => new CalendarRow(RowKind.Day, item.StartAt, item.EndAt, item.Title)));
        if (upcomingExpanded)
            RefreshUpcoming();
    }

    private void UpdateDateGrid(DateTime date, DateTime today, bool refreshGrid)
    {
        DateTime previous = selected;
        DateTime first = MonthCalendar.FirstCell(date);
        bool rebuild = refreshGrid || firstCell != first || displayedOptions != display;
        selected = date;
        firstCell = first;

        if (rebuild)
        {
            SetWindowTextW(GetDlgItem(window, 4), date.ToString("yyyy年M月"));
            for (int i = 0; i < 42; i++)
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
    }

    private void UpdateDateCell(DateTime day, DateTime today)
    {
        int index = (day - firstCell).Days;
        if ((uint)index >= 42)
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
                SetFocus(GetDlgItem(panel.window, GetKeyState(0x10) < 0 ? 3 : 7));
                return 0;
            }
            DateTime date = panel.selected;
            DateTime? next = key switch
            {
                0x25 => date.AddDays(-1), 0x27 => date.AddDays(1),
                0x26 => date.AddDays(-7), 0x28 => date.AddDays(7),
                0x21 => date.AddMonths(-1), 0x22 => date.AddMonths(1),
                0x24 => DateTime.Today, _ => null
            };
            if (next.HasValue)
            {
                try
                {
                    panel.SelectDate(next.Value);
                    SetFocus(GetDlgItem(panel.window, 100 + (panel.selected - panel.firstCell).Days));
                }
                catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
                {
                    MessageBoxW(panel.window, error.Message, "月历操作失败", 0x10);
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
        if (message == 0x110) { SetWindowLongPtrW(hwnd, offset, lParam); return 1; }
        var state = GetWindowLongPtrW(hwnd, offset);
        if (state == 0 || GCHandle.FromIntPtr(state).Target is not CalendarPanel { window: not 0 } panel) return 0;
        if (panel.placement?.Handle(message, wParam, lParam) == true) return 1;
        try
        {
            switch (message)
            {
                case 0x10: panel.Dispose(); return 1;
                case 0x111 when (wParam >> 16) == 0:
                    int id = (ushort)wParam;
                    if (id == 1 && panel.selected.Year > 1) panel.SelectDate(panel.selected.AddMonths(-1));
                    else if (id == 2 && panel.selected.Year < 9999) panel.SelectDate(panel.selected.AddMonths(1));
                    else if (id == 3) panel.SelectDate(DateTime.Today);
                    else if (id == 7) panel.NewEvent();
                    else if (id == UpcomingToggleId) panel.ToggleUpcoming();
                    else if (id == MilestoneButtonId) panel.EditMilestone();
                    else if (id is >= 100 and < 142) panel.SelectDate(panel.firstCell.AddDays(id - 100));
                    return 1;
                case 0x113 when wParam == ListRefreshTimer:
                    panel.FillPendingLists();
                    return 1;
                case 0x113 when wParam == WidgetDrawingIdle.Timer:
                    if (panel.drawingIdle.ShouldRelease(hwnd) && panel.renderer is not null)
                    {
                        panel.ReleaseDrawing();
                        const int HeapOptimizeResources = 3;
                        var info = new HeapOptimizeInfo { Version = 1 };
                        _ = HeapSetInformation(GetProcessHeap(), HeapOptimizeResources, &info, (nuint)sizeof(HeapOptimizeInfo));
                    }
                    return 1;
                case 0x001E when !panel.hosted: // The normal host forwards the system broadcast via its tray.
                case 0x113 when wParam == DayTimer:
                    panel.ScheduleDayRefresh();
                    panel.SelectDate(panel.selected, refreshGrid: true);
                    return 1;
                case 0x2B:
                    var item = (DrawItem*)lParam;
                    if (item->Id is < 100 or >= 142) return 0;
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
            if (message != 0x2B) MessageBoxW(hwnd, error.Message, "月历操作失败", 0x10);
        }
        return 0;
    }
}
