namespace DeskKit.Widgets;

public static class HolidaySchedule
{
    public static string Mark(DateTime date)
    {
        int day = date.Month * 100 + date.Day;
        return date.Year switch
        {
            2026 => day switch
            {
                104 or 214 or 228 or 509 or 920 or 1010 => "班",
                >= 101 and <= 103 or >= 215 and <= 223 or >= 404 and <= 406 or
                >= 501 and <= 505 or >= 619 and <= 621 or >= 925 and <= 927 or
                >= 1001 and <= 1007 => "休",
                _ => ""
            },
            2027 => day switch
            {
                131 or 214 or 508 or 926 or 1009 => "班",
                >= 101 and <= 103 or >= 205 and <= 213 or >= 403 and <= 405 or
                >= 501 and <= 505 or 609 or 915 or >= 1001 and <= 1007 => "休",
                _ => ""
            },
            _ => ""
        };
    }
}
