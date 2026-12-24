using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private const int CalendarCloseId = 17, CalendarMenuId = 18, ClockId = 19, DailyEggId = 27;
    private const uint SurfaceMessage = 0x805A;
    private const nuint ClockTimer = 0xD403;
    private CalendarDesktopRenderer? surface;
    private bool surfacePending, surfaceReady;
    private int dailyCount, dailyHeight;

    private int DesktopDip(int dip) => (int)Math.Round(dip * GetDpiForWindow(window) / 96d);
    private const int CalendarGridTop = 128, CalendarDayHeight = 48;
    private static int DayTop(CalendarView mode) => mode == CalendarView.Agenda ? 106 :
        CalendarGridTop + (mode == CalendarView.Month ? 6 : 1) * CalendarDayHeight + 6;
    private int FooterTop(CalendarView mode, int listHeight) => DesktopDip(DayTop(mode) + 34) + listHeight;
    private int DesktopHeight(CalendarView mode, bool expanded, int listHeight) =>
        FooterTop(mode, listHeight) + DesktopDip(expanded ? 174 : 70);

    private int DailyRowHeight()
    {
        int height = (int)SendMessageW(GetDlgItem(window, DayListId), 0x1A1, 0, 0); // LB_GETITEMHEIGHT
        return height > 0 ? height : throw new InvalidOperationException("无法读取日程列表行高。");
    }

    private int DesiredListHeight(int count, int rowHeight) => Math.Min(count, Math.Max(1, DesktopDip(120) / rowHeight)) * rowHeight;

    private void ResizeDesktopView(CalendarView mode, bool expanded, int count, bool avoidOverlap)
    {
        int rowHeight = DailyRowHeight();
        int minimum = count == 0 ? 0 : rowHeight;
        for (int height = DesiredListHeight(count, rowHeight); height >= minimum; height -= rowHeight)
        {
            if (!placement!.TryResize(DesktopHeight(mode, expanded, height), OccupiedWindows?.Invoke() ?? [], avoidOverlap))
                continue;
            dailyHeight = height;
            return;
        }
        throw new InvalidOperationException("当前工作区没有足够空间展开日历，请先移动其他组件。");
    }

    private void ResizeDailyList(int count)
    {
        int height = DesiredListHeight(count, DailyRowHeight());
        if (count == dailyCount && height == dailyHeight) return;
        if (surfaceReady && height != dailyHeight)
            ResizeDesktopView(view, upcomingExpanded, count, avoidOverlap: height > dailyHeight);
        else if (!surfaceReady)
            dailyHeight = height;
        dailyCount = count;
        if (surfaceReady) LayoutDesktopView();
    }

    private void InitializeDesktopSurface()
    {
        foreach (int id in new[] { 1, 2, CalendarMenuId, CalendarCloseId }) ActionHint.Attach(GetDlgItem(window, id));
        nint state = GCHandle.ToIntPtr(self);
        foreach (int id in new[] { 4, 5, 9, 16, ClockId, CalendarCloseId, CalendarMenuId, 20, 21, 22, 23, 24, 25, 26 })
            if (!SetWindowSubclass(GetDlgItem(window, id), &FooterKeyProc, 1, state)) throw new Win32Exception();
        nint style = GetWindowLongPtrW(window, -16);
        SetWindowLongPtrW(window, -16, style & ~0x00C40000); // preserve the system menu, remove the native frame
        nint extended = GetWindowLongPtrW(window, -20);
        SetWindowLongPtrW(window, -20, extended | 0x00080000); // WS_EX_LAYERED
        if (!SetWindowPos(window, 0, 0, 0, DesktopDip(308), DesktopHeight(view, false, dailyHeight), 0x36)) throw new Win32Exception();
        ResizeDesktopView(view, false, dailyCount, avoidOverlap: false);
        SetWindowTextW(GetDlgItem(window, 1), "上周");
        SetWindowTextW(GetDlgItem(window, 2), "下周");
        LayoutDesktopView();
        surfaceReady = true;
        UpdateClock();
    }

    private void LayoutDesktopView()
    {
        void Move(int id, int x, int y, int width, int height)
        {
            if (!SetWindowPos(GetDlgItem(window, id), 0, DesktopDip(x), DesktopDip(y), DesktopDip(width), DesktopDip(height), 0x14))
                throw new Win32Exception();
        }
        Move(ClockId, 14, 4, 206, 64);
        Move(DailyEggId, 222, 8, 26, 28);
        Move(CalendarMenuId, 250, 8, 26, 28);
        Move(CalendarCloseId, 278, 8, 24, 28);
        Move(4, 14, 72, 83, 28);
        Move(1, 100, 72, 34, 28);
        Move(3, 136, 72, 42, 28);
        Move(2, 180, 72, 34, 28);
        Move(16, 216, 72, 30, 28);
        Move(ViewId, 248, 72, 52, 100);
        for (int i = 0; i < 7; i++)
        {
            Move(20 + i, 14 + i * 40, 102, 40, 22);
            ShowWindow(GetDlgItem(window, 20 + i), VisibleDays > 0 ? 8 : 0);
        }
        for (int i = 0; i < 42; i++)
        {
            Move(100 + i, 14 + i % 7 * 40, CalendarGridTop + i / 7 * CalendarDayHeight, 40, CalendarDayHeight);
            ShowWindow(GetDlgItem(window, 100 + i), i < VisibleDays ? 8 : 0);
        }
        int day = DayTop(view), footer = FooterTop(view, dailyHeight);
        Move(5, 14, day, 198, 28);
        Move(7, 218, day, 76, 28);
        nint list = GetDlgItem(window, DayListId);
        if (dailyHeight == 0 && GetFocus() == list) SetFocus(GetDlgItem(window, 7));
        if (!SetWindowPos(list, 0, DesktopDip(14), DesktopDip(day + 28), DesktopDip(280), dailyHeight, 0x14))
            throw new Win32Exception();
        ShowWindow(list, dailyHeight > 0 ? 8 : 0);

        // Use the actual native list height, so every footer offset includes complete rows at any DPI.
        void MoveFooter(int id, int x, int y, int width, int height)
        {
            if (!SetWindowPos(GetDlgItem(window, id), 0, DesktopDip(x), footer + DesktopDip(y), DesktopDip(width), DesktopDip(height), 0x14))
                throw new Win32Exception();
        }
        MoveFooter(UpcomingToggleId, 14, 0, 154, 30);
        MoveFooter(MilestoneButtonId, 174, 0, 120, 30);
        MoveFooter(OrganizeId, 14, 34, 90, 30);
        MoveFooter(NewNoteId, 109, 34, 90, 30);
        MoveFooter(SearchId, 204, 34, 90, 30);
        MoveFooter(UpcomingLabelId, 14, 70, 280, 24);
        MoveFooter(UpcomingListId, 14, 94, 280, 68);
        QueueSurface();
    }

    private void UpdateClock(bool minuteTick = false)
    {
        if (!surfaceReady) return;
        DateTime now = DateTime.Now;
        SetWindowTextW(GetDlgItem(window, ClockId), now.ToString("HH:mm"));
        SetTimer(window, ClockTimer, (uint)Math.Max(1, 60000 - now.Second * 1000 - now.Millisecond), 0);
        // A lone clock tick has no follow-up frames. The layered window retains the pixels.
        if (minuteTick && surfaceReady && !surfacePending && surface is null && renderer is null)
        {
            PresentSurface(singleFrame: true);
            return;
        }
        QueueSurface();
    }

    private void QueueSurface()
    {
        if (!surfaceReady || surfacePending || window == 0 || !IsWindowVisible(window)) return;
        surfacePending = PostMessageW(window, SurfaceMessage, 0, 0);
    }

    private bool HandleDesktopControl(nint control, uint message)
    {
        if (!surfaceReady) return false;
        if (message == 0x000F)
        {
            SkipPaint(control);
            return true;
        }
        if (message is 0x0007 or 0x0008) QueueSurface();
        return message == 0x0014;
    }

    private void PresentSurface(bool singleFrame = false)
    {
        if (!surfaceReady || !IsWindowVisible(window) || !GetClientRect(window, out var client) ||
            !GetWindowRect(window, out var outer) || client.Right <= 0 || client.Bottom <= 0) return;
        var elements = new List<CalendarElement>();
        nint focus = GetFocus();
        Rectangle Bounds(int id)
        {
            GetWindowRect(GetDlgItem(window, id), out var rect);
            return Rectangle.FromLTRB(rect.Left - outer.Left, rect.Top - outer.Top, rect.Right - outer.Left, rect.Bottom - outer.Top);
        }
        void Add(int id, CalendarElementKind kind, string? label = null)
        {
            nint control = GetDlgItem(window, id);
            if (IsWindowVisible(control))
                elements.Add(new(Bounds(id), label ?? ReadInput(window, id), kind, Focused: focus == control));
        }
        Add(ClockId, CalendarElementKind.Clock);
        Add(DailyEggId, CalendarElementKind.Gift, "");
        Add(CalendarMenuId, CalendarElementKind.Button, "≡");
        Add(CalendarCloseId, CalendarElementKind.Button, "×");
        Add(4, CalendarElementKind.Text);
        Add(1, CalendarElementKind.Button, "‹");
        Add(2, CalendarElementKind.Button, "›");
        Add(3, CalendarElementKind.Button);
        Rectangle selector = Bounds(ViewId);
        elements.Add(new(new(selector.X, selector.Y, selector.Width, DesktopDip(28)),
            (view switch { CalendarView.Week => "周", CalendarView.Month => "月", _ => "日程" }) + " ▾", CalendarElementKind.Button, Focused: focus == GetDlgItem(window, ViewId)));
        for (int i = 0; i < 7; i++) Add(20 + i, CalendarElementKind.Button);
        for (int i = 0; i < VisibleDays; i++)
        {
            DateTime date = firstCell.AddDays(i);
            elements.Add(new(Bounds(100 + i), date.Day.ToString(), CalendarElementKind.Day, DateSubtitle(date), Holiday(date),
                date == selected, date == DateTime.Today, date.Month != selected.Month, focus == GetDlgItem(window, 100 + i)));
        }
        Add(5, CalendarElementKind.Text);
        Add(7, CalendarElementKind.Button);
        Add(UpcomingToggleId, CalendarElementKind.Button, upcomingExpanded ? "收起近期日程和待办" : "近期日程和待办 ▾");
        Add(MilestoneButtonId, CalendarElementKind.Button, "倒数日／纪念日");
        Add(OrganizeId, CalendarElementKind.Button, "整理");
        Add(NewNoteId, CalendarElementKind.Button, "便签");
        Add(SearchId, CalendarElementKind.Button, "搜索");
        Add(UpcomingLabelId, CalendarElementKind.Text);
        AddRows(DayListId);
        AddRows(UpcomingListId);
        if (singleFrame)
        {
            using (var clockFrame = new CalendarDesktopRenderer())
                clockFrame.Present(window, client.Right, client.Bottom, GetDpiForWindow(window), elements);
            IdleMemory.OptimizeNativeHeaps();
            return;
        }
        drawingIdle.Mark(window);
        (surface ??= new()).Present(window, client.Right, client.Bottom, GetDpiForWindow(window), elements);

        void AddRows(int id)
        {
            nint list = GetDlgItem(window, id);
            if (!IsWindowVisible(list)) return;
            Rectangle listBounds = Bounds(id);
            int count = (int)SendMessageW(list, GetRowCount, 0, 0), first = (int)SendMessageW(list, 0x18E, 0, 0);
            int selectedRow = (int)SendMessageW(list, 0x188, 0, 0);
            int caretRow = focus == list && count > 0 ? (int)SendMessageW(list, 0x19F, 0, 0) : -1; // LB_GETCARETINDEX
            bool drewFocus = false;
            for (int index = Math.Max(0, first); index < count; index++)
            {
                Rect rect;
                if (SendMessageW(list, 0x198, (nuint)index, (nint)(&rect)) < 0 || rect.Top >= listBounds.Height) break;
                Rectangle row = Rectangle.Intersect(listBounds, Rectangle.FromLTRB(listBounds.Left + rect.Left, listBounds.Top + rect.Top,
                    listBounds.Left + rect.Right, listBounds.Top + rect.Bottom));
                if (row.Height <= 0) continue;
                int length = (int)SendMessageW(list, GetRowLength, (nuint)index, 0);
                if (length < 0) continue;
                char[] buffer = new char[length + 1];
                fixed (char* pointer = buffer) SendMessageW(list, GetRowText, (nuint)index, (nint)pointer);
                bool focused = caretRow == index;
                elements.Add(new(row, new string(buffer, 0, length), CalendarElementKind.ListRow,
                    Selected: selectedRow == index, Focused: focused));
                drewFocus |= focused;
            }
            // An empty list or one whose caret is outside the visible rows still owns keyboard focus.
            if (focus == list && !drewFocus)
                elements.Add(new(listBounds, "", Focused: true));
        }
    }

    private void MoveDesktopPanel(nint parameter)
    {
        if (unchecked((short)(parameter >> 16)) >= DesktopDip(72)) return;
        var point = new NativePoint { X = unchecked((short)parameter), Y = unchecked((short)(parameter >> 16)) };
        if (!ClientToScreen(window, ref point)) return;
        ReleaseCapture();
        SendMessageW(window, 0xA1, 2, unchecked((nint)((ushort)point.X | ((uint)(ushort)point.Y << 16)))); // WM_NCLBUTTONDOWN/HTCAPTION
    }

    private static void SkipPaint(nint hwnd)
    {
        BeginPaint(hwnd, out PaintState paint);
        EndPaint(hwnd, in paint);
    }

    [StructLayout(LayoutKind.Sequential)] private struct PaintState
    {
        public nint Dc;
        public int Erase;
        public Rect Bounds;
        public int Restore, IncUpdate;
        public fixed byte Reserved[32];
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [DllImport("user32")] private static extern bool ClientToScreen(nint hwnd, ref NativePoint point);
    [DllImport("user32")] private static extern nint BeginPaint(nint hwnd, out PaintState paint);
    [DllImport("user32")] private static extern bool EndPaint(nint hwnd, in PaintState paint);
    [DllImport("user32")] private static extern nint GetFocus();
    [DllImport("user32")] private static extern bool ReleaseCapture();
    [DllImport("user32", ExactSpelling = true)] private static extern bool PostMessageW(nint hwnd, uint message, nuint wp, nint lp);
}
