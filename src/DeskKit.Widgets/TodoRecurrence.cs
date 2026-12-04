namespace DeskKit.Widgets;

public enum TodoRepeat { None, Daily, Weekdays, Weekly }

internal static class TodoRecurrence
{
    internal static TodoRepeat Read(string? key) => key switch
    {
        "daily" => TodoRepeat.Daily,
        "weekdays" => TodoRepeat.Weekdays,
        "weekly" => TodoRepeat.Weekly,
        _ => TodoRepeat.None
    };

    internal static string? Key(TodoRepeat repeat) => repeat switch
    {
        TodoRepeat.Daily => "daily",
        TodoRepeat.Weekdays => "weekdays",
        TodoRepeat.Weekly => "weekly",
        _ => null
    };

    internal static DateTimeOffset? Next(TodoRepeat repeat, DateTimeOffset due, DateTimeOffset completedAt, TimeZoneInfo zone)
    {
        if (repeat == TodoRepeat.None)
            return null;
        DateTime original = TimeZoneInfo.ConvertTime(due, zone).DateTime;
        DateTime now = TimeZoneInfo.ConvertTime(completedAt, zone).DateTime;
        int step = repeat == TodoRepeat.Weekly ? 7 : 1;
        int days = (now.Date - original.Date).Days;
        try
        {
            DateTime next = original.AddDays(Math.Max(1, days / step) * step);
            if (next <= now)
                next = next.AddDays(step);
            if (repeat == TodoRepeat.Weekdays)
            {
                next = next.DayOfWeek switch
                {
                    DayOfWeek.Saturday => next.AddDays(2),
                    DayOfWeek.Sunday => next.AddDays(1),
                    _ => next
                };
            }
            while (zone.IsInvalidTime(next))
                next = next.AddMinutes(1);
            return new DateTimeOffset(next, zone.GetUtcOffset(next));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
