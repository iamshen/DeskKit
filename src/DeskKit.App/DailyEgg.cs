using DeskKit.Widgets;

namespace DeskKit.App;

internal static class DailyEgg
{
    public static void Open(nint owner)
    {
        var today = DateTime.Today;
        var date = DateOnly.FromDateTime(today);
        string stamp = Festival(today);
        var term = SolarTerms.Name(today);
        string? fact = TermFact(term);
        if (stamp.Length == 0 && fact != null) stamp = term;
        if (stamp.Length == 0 && (date.Month, date.Day) == (2, 29))
        {
            stamp = "加一天";
            fact = "这张日历有点稀有。公历每 400 年只有 97 个二月二十九日，今天这张归你了。";
        }
        else if (stamp.Length == 0 && (date.Month, date.Day) == (3, 14))
        {
            stamp = "圆周率";
            fact = "把今天写成 3.14，再等到 1 点 59 分 26 秒，就能拼出圆周率的前八位数字。";
        }
        DailyEggCard.Show(owner, date, fact ?? ReadFact(date), stamp.Length == 0 ? "今日" : stamp);
    }

    private static string ReadFact(DateOnly date)
    {
        // 137 与 500 互质，打散相邻主题，500 天内不重复索引。
        int index = date.DayNumber * 137 % 500;
        using var stream = typeof(DailyEgg).Assembly.GetManifestResourceStream("DailyFacts.txt")!;
        using var reader = new StreamReader(stream);
        for (int i = 0; i < index; i++) reader.ReadLine();
        return reader.ReadLine()!;
    }

    private static string Festival(DateTime date) =>
        MonthCalendar.LunarFestivalDate(date) switch
        {
            (1, 1) => "春节",
            (1, 15) => "元宵",
            (5, 5) => "端午",
            (7, 7) => "七夕",
            (8, 15) => "中秋",
            (9, 9) => "重阳",
            (12, 8) => "腊八",
            (12, >= 29) when MonthCalendar.LunarFestivalDate(date.AddDays(1)) == (1, 1) => "除夕",
            _ => (date.Month, date.Day) switch
            {
                (1, 1) => "元旦",
                (2, 14) => "情人节",
                (3, 8) => "妇女节",
                (3, 12) => "植树节",
                (5, 1) => "劳动节",
                (6, 1) => "儿童节",
                (9, 10) => "教师节",
                (10, 1) => "国庆",
                (12, 24) => "平安夜",
                (12, 25) => "圣诞",
                _ => ""
            }
        };

    // 香港天文台 https://www.hko.gov.hk/sc/gts/time/24solarterms.htm
    private static string? TermFact(string term) => term switch
    {
        "小寒" => "公历新年后的第一个节气是小寒。此时北半球刚过冬至，白天已经在慢慢变长。",
        "大寒" => "从立春开始数，大寒是二十四节气的最后一站。再过一个节气，就又回到春天了。",
        "立春" => "立春由太阳的位置决定，春节则是农历正月的第一个朔日。两个日子有时前后换位，甚至会落在同一天。",
        "雨水" => "雨水的名字来自物候，日期却由太阳决定。即使今天一滴雨也没有，节气照样准时到来。",
        "惊蛰" => "惊蛰的“蛰”说的是小动物藏起来越冬。远在南半球，此时的季节却已经走向秋天。",
        "春分" => "天文学家给太阳在天空中的周年路线标了刻度。春分点正是这把圆形尺子的零点。",
        "清明" => "清明既是节日，也是节气。它看的是太阳走到了哪里，所以公历日期比大多数农历节日稳定。",
        "谷雨" => "谷雨是春季的最后一个节气。从春分到今天，太阳在黄道上刚好又走过了三十度。",
        "立夏" => "立夏并非每个地方同时入夏。节气用太阳的位置划分季节，不用你窗外温度计的读数。",
        "小满" => "节气里有小暑和大暑、小雪和大雪，唯独小满没有“大满”。排在它后面的是芒种。",
        "芒种" => "把立春当第一站，芒种恰好是第九站。再往前走十五度，太阳就抵达夏至点。",
        "夏至" => "北半球白昼最长的时候，南半球却迎来最长的夜。两边的至日，其实是同一个瞬间。",
        "小暑" => "小暑时北半球正热，地球却在远日点附近。季节的变化主要来自地轴的倾斜。",
        "大暑" => "大暑和大寒隔着半圈黄道。把一年画成一个圆，它们恰好坐在彼此正对面。",
        "立秋" => "立秋是从立春起数的第十三个节气。此时太阳在黄道上已经从立春的位置走过了半圈。",
        "处暑" => "处暑与雨水相隔十二个节气。这两个名字一个讲暑热，一个讲降水，却都属于历法中的“中气”。",
        "白露" => "白露落在处暑和秋分之间。若按太阳走过的角度量，今天离两头恰好都是十五度。",
        "秋分" => "秋分时太阳直射赤道，正从北向南穿过天球赤道。下一次穿回来，就是春分了。",
        "寒露" => "白露和寒露中间隔着秋分。两个带“露”字的节气，分别在秋分点前后十五度。",
        "霜降" => "霜降是秋天的最后一个节气。节气名称反映了古代中原一带的气候，别处未必已经结霜。",
        "立冬" => "立冬是冬季的开头，冬至则在冬季中间。把黄道上的冬季分成两半，分界线就是冬至。",
        "小雪" => "二十四节气中连续两站都带“雪”字。小雪和大雪相隔的是固定的十五度，并非固定的十五天。",
        "大雪" => "大雪和芒种的名字看起来毫不相干，在黄道上却正好相对，一个在二百五十五度，一个在七十五度。",
        "冬至" => "农历十一月又叫冬月。历法把冬至落入的那个农历月定为十一月，所以冬至总在冬月里。",
        _ => null
    };
}
