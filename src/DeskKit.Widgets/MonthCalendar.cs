using System.Globalization;

namespace DeskKit.Widgets;

public static class MonthCalendar
{
    private static readonly ChineseLunisolarCalendar Lunar = new();
    private static readonly string[] Months = ["正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊"];
    private const string Digits = "〇一二三四五六七八九";

    public static DateTime FirstCell(DateTime date)
    {
        var first = new DateTime(date.Year, date.Month, 1);
        return first.AddDays(-((int)first.DayOfWeek + 6) % 7);
    }

    public static (int Month, int Day) LunarFestivalDate(DateTime date)
    {
        if (date < Lunar.MinSupportedDateTime || date > Lunar.MaxSupportedDateTime)
            return default;
        int leap = Lunar.GetLeapMonth(Lunar.GetYear(date));
        int month = Lunar.GetMonth(date);
        if (month == leap) return default;
        return (leap > 0 && month > leap ? month - 1 : month, Lunar.GetDayOfMonth(date));
    }

    public static string LunarLabel(DateTime date)
    {
        if (date < Lunar.MinSupportedDateTime || date > Lunar.MaxSupportedDateTime)
            return "";
        int day = Lunar.GetDayOfMonth(date);
        if (day == 1)
        {
            int leap = Lunar.GetLeapMonth(Lunar.GetYear(date));
            int month = Lunar.GetMonth(date);
            return (leap == month ? "闰" : "") + Months[month - 1 - (leap > 0 && month >= leap ? 1 : 0)] + "月";
        }
        return day switch
        {
            10 => "初十", 20 => "二十", 30 => "三十",
            _ => (day < 10 ? "初" : day < 20 ? "十" : "廿") + Digits[day % 10]
        };
    }
}
