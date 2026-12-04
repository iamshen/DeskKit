namespace DeskKit.Widgets;

internal static class CalendarRecurrence
{
    internal static void Append(List<CalendarEvent> results, CalendarEvent item, long from, long until)
    {
        if (item.StartAt < until && item.EndAt > from)
            results.Add(item);
        if (item.RepeatRule is not ("daily" or "weekly" or "monthly" or "yearly"))
            return;

        long duration = item.EndAt - item.StartAt;
        var origin = LocalTime(item.StartAt);
        var earliest = LocalTime(Math.Max(DateTimeOffset.MinValue.ToUnixTimeSeconds(), from - duration));
        var last = LocalTime(until);
        int Period(DateTime date) => item.RepeatRule switch
        {
            "daily" => (date.Date - origin.Date).Days,
            "weekly" => (date.Date - origin.Date).Days / 7,
            "monthly" => (date.Year - origin.Year) * 12 + date.Month - origin.Month,
            _ => date.Year - origin.Year
        };
        int firstPeriod = Math.Max(1, Period(earliest) - 1);
        int lastPeriod = Period(last) + 1;
        for (int period = firstPeriod; period <= lastPeriod; period++)
        {
            DateTime date;
            try
            {
                date = item.RepeatRule switch
                {
                    "daily" => origin.AddDays(period),
                    "weekly" => origin.AddDays(period * 7),
                    "monthly" => origin.AddMonths(period),
                    _ => origin.AddYears(period)
                };
            }
            catch (ArgumentOutOfRangeException) { break; }
            if ((item.RepeatRule is "monthly" or "yearly" && date.Day != origin.Day) ||
                TimeZoneInfo.Local.IsInvalidTime(date))
                continue;
            var instant = TimeZoneInfo.ConvertTimeToUtc(date, TimeZoneInfo.Local);
            long start = new DateTimeOffset(instant).ToUnixTimeSeconds();
            long end = start + duration;
            if (start < until && end > from && end <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
                results.Add(item with { StartAt = start, EndAt = end });
        }
    }

    private static DateTime LocalTime(long seconds) =>
        DateTimeOffset.FromUnixTimeSeconds(seconds).ToLocalTime().DateTime;
}
