
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private const int DayListId = 6;
    private const nuint ListRefreshTimer = 0xD402;
    private const int LargeListThreshold = 128;
    private const uint ResetRows = 0x184, AddRow = 0x180, GetRowCount = 0x18B,
        GetRowLength = 0x18A, GetRowText = 0x189, SetRedraw = 0x0B;
    private const string UpcomingTitle = "未来七天的日程与待办";

    private ListLoad? dailyRows, upcomingRows;
    private bool refreshAfterUpcoming;

    private enum RowKind { Day, Event, Todo, Milestone }
    private readonly record struct CalendarRow(RowKind Kind, long Start, long End, string Text)
    {
        public bool TryFormat(Span<char> destination, out int length)
        {
            switch (Kind)
            {
                case RowKind.Day:
                    return destination.TryWrite($"{LocalTime(Start):M/d HH:mm} – {LocalTime(End):M/d HH:mm}  {Text}", out length);
                case RowKind.Event:
                    return destination.TryWrite($"日程  {LocalTime(Start):M月d日 HH:mm}  {Text}", out length);
                case RowKind.Todo:
                    return destination.TryWrite($"待办  {LocalTime(Start):M月d日 HH:mm}  {Text}", out length);
                default:
                    length = Text.Length;
                    return Text.AsSpan().TryCopyTo(destination);
            }
        }
    }

    private sealed class ListLoad(nint window, nint label, string title, IEnumerator<CalendarRow> source) : IDisposable
    {
        public readonly nint Window = window;
        public readonly nint Label = label;
        public readonly string Title = title;
        public readonly IEnumerator<CalendarRow> Source = source;
        public void Dispose() => Source.Dispose();
    }

    private void UpdateList(int listId, int labelId, string title, int count, IEnumerable<CalendarRow> source)
    {
        bool upcoming = listId == UpcomingListId;
        ref ListLoad? pending = ref (upcoming ? ref upcomingRows : ref dailyRows);
        nint list = GetDlgItem(window, listId), label = GetDlgItem(window, labelId);
        if (pending is null && count >= LargeListThreshold &&
            SendMessageW(list, GetRowCount, 0, 0) == count && SameRows(list, source))
        {
            SetWindowTextW(label, title);
            return;
        }

        pending?.Dispose();
        pending = null;
        var update = new ListLoad(list, label, title, source.GetEnumerator());
        SendMessageW(list, ResetRows, 0, 0);
        if (count < LargeListThreshold)
        {
            using (update) FillRows(update, limited: false);
            SetWindowTextW(label, title);
            return;
        }

        pending = update;
        SetWindowTextW(label, title + "（正在更新…）");
        if (SetTimer(window, ListRefreshTimer, 1, 0) == 0)
        {
            pending = null;
            using (update) FillRows(update, limited: false);
            SetWindowTextW(label, title);
        }
    }

    private static bool SameRows(nint list, IEnumerable<CalendarRow> rows)
    {
        Span<char> expectedBuffer = stackalloc char[256];
        Span<char> actualBuffer = stackalloc char[256];
        int index = 0;
        foreach (var row in rows)
        {
            var expected = FormatRow(row, expectedBuffer)[..^1];
            if (SendMessageW(list, GetRowLength, (nuint)index, 0) != expected.Length)
                return false;
            Span<char> actual = expected.Length < actualBuffer.Length
                ? actualBuffer
                : new char[expected.Length + 1];
            fixed (char* text = actual)
            {
                if (SendMessageW(list, GetRowText, (nuint)index, (nint)text) != expected.Length ||
                    !actual[..expected.Length].SequenceEqual(expected))
                    return false;
            }
            index++;
        }
        return true;
    }

    private static ReadOnlySpan<char> FormatRow(CalendarRow row, Span<char> buffer)
    {
        if (!row.TryFormat(buffer[..^1], out int length))
        {
            buffer = new char[checked(row.Text.Length + 48)];
            if (!row.TryFormat(buffer[..^1], out length))
                throw new InvalidOperationException("无法格式化月历列表行。");
        }
        buffer[length] = '\0';
        return buffer[..(length + 1)];
    }

    private static bool FillRows(ListLoad update, bool limited)
    {
        bool redraw = IsWindowVisible(update.Window);
        if (redraw) SendMessageW(update.Window, SetRedraw, 0, 0);
        try
        {
            Span<char> buffer = stackalloc char[256];
            long started = Stopwatch.GetTimestamp();
            int written = 0;
            while (update.Source.MoveNext())
            {
                var value = FormatRow(update.Source.Current, buffer);
                fixed (char* text = value)
                {
                    if (SendMessageW(update.Window, AddRow, 0, (nint)text) < 0)
                        throw new InvalidOperationException("无法显示完整的月历列表。");
                }
                if (limited && ++written % 32 == 0 && Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 6)
                    return false;
            }
            return true;
        }
        finally
        {
            if (redraw)
            {
                SendMessageW(update.Window, SetRedraw, 1, 0);
                InvalidateRect(update.Window, 0, true);
            }
        }
    }

    private void FillPendingLists()
    {
        Advance(ref dailyRows, upcoming: false);
        Advance(ref upcomingRows, upcoming: true);
        if (dailyRows is null && upcomingRows is null)
            KillTimer(window, ListRefreshTimer);
        if (upcomingRows is null && refreshAfterUpcoming)
        {
            refreshAfterUpcoming = false;
            RefreshUpcoming();
        }
    }

    private void Advance(ref ListLoad? pending, bool upcoming)
    {
        if (pending is not { } update)
            return;
        try
        {
            if (!FillRows(update, limited: true))
                return;
        }
        catch
        {
            pending = null;
            update.Dispose();
            if (upcoming)
                refreshAfterUpcoming = false;
            SendMessageW(update.Window, ResetRows, 0, 0);
            SetWindowTextW(update.Label, update.Title);
            throw;
        }

        pending = null;
        update.Dispose();
        SetWindowTextW(update.Label, update.Title);
    }

    private void StopListUpdates()
    {
        if (window != 0)
            KillTimer(window, ListRefreshTimer);
        CancelDailyRows();
        CancelUpcomingRows();
    }

    private void CancelDailyRows()
    {
        dailyRows?.Dispose();
        dailyRows = null;
    }

    private void CancelUpcomingRows()
    {
        upcomingRows?.Dispose();
        upcomingRows = null;
        refreshAfterUpcoming = false;
    }

    [DllImport("user32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);
}
