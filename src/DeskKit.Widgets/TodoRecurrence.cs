namespace DeskKit.Widgets;

public enum TodoRepeat { None, Daily, Weekdays, Weekly, Monthly }

internal static class TodoRecurrence
{
    internal static TodoRepeat Read(string? key) => key switch
    {
        "daily" => TodoRepeat.Daily,
        "weekdays" => TodoRepeat.Weekdays,
        "weekly" => TodoRepeat.Weekly,
        "monthly" => TodoRepeat.Monthly,
        _ => TodoRepeat.None
    };

    internal static string? Key(TodoRepeat repeat) => repeat switch
    {
        TodoRepeat.Daily => "daily",
        TodoRepeat.Weekdays => "weekdays",
        TodoRepeat.Weekly => "weekly",
        TodoRepeat.Monthly => "monthly",
        _ => null
    };

    internal static DateTimeOffset? Next(TodoRepeat repeat, DateTimeOffset due, DateTimeOffset completedAt, TimeZoneInfo zone,
        int monthDay = 0)
    {
        if (repeat == TodoRepeat.None)
            return null;
        DateTime original = TimeZoneInfo.ConvertTime(due, zone).DateTime;
        DateTime now = TimeZoneInfo.ConvertTime(completedAt, zone).DateTime;
        int step = repeat == TodoRepeat.Weekly ? 7 : 1;
        int days = (now.Date - original.Date).Days;
        try
        {
            DateTime next;
            if (repeat == TodoRepeat.Monthly)
                next = NextMonth(original, now, monthDay == 0 ? original.Day : monthDay);
            else
            {
                next = original.AddDays(Math.Max(1, days / step) * step);
                if (next <= now)
                    next = next.AddDays(step);
            }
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

    private static DateTime NextMonth(DateTime original, DateTime now, int day)
    {
        var first = new DateTime(original.Year, original.Month, 1).Add(original.TimeOfDay);
        int months = (now.Year - original.Year) * 12 + now.Month - original.Month;
        DateTime target = first.AddMonths(Math.Max(1, months));
        DateTime next = WithinMonth(target);
        return next > now ? next : WithinMonth(target.AddMonths(1));

        DateTime WithinMonth(DateTime month) => month.AddDays(Math.Min(day, DateTime.DaysInMonth(month.Year, month.Month)) - 1);
    }
}
