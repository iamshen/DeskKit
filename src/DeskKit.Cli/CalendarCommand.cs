using System.Text.Json;
using System.Text.Json.Serialization;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.Cli;

internal static class CalendarCommand
{
    internal const string Usage = "deskkit-cli --event <数据目录> add <标题> <起始Unix秒> <结束Unix秒> [提前分钟 toast|dialog 重复规则|- 颜色] | list <起始Unix秒> <结束Unix秒>";

    internal static int Run(string[] args)
    {
        try
        {
            if (args is [_, var directory, "list", var from, var to] &&
                long.TryParse(from, out long start) && long.TryParse(to, out long end))
            {
                var events = new CalendarStore(directory).List(start, end);
                Console.WriteLine(JsonSerializer.Serialize(events, CalendarReport.Default.IReadOnlyListCalendarEvent));
                return 0;
            }
            if (args is [_, var data, "add", var title, var first, var last, ..] &&
                args.Length is 6 or 10 && long.TryParse(first, out start) && long.TryParse(last, out end))
            {
                var store = new CalendarStore(data);
                if (args.Length == 6)
                    Console.WriteLine(store.Add(title, start, end));
                else if (int.TryParse(args[6], out int minutes))
                    Console.WriteLine(store.Add(title, start, end, minutes, args[7], args[8] == "-" ? null : args[8], args[9]));
                else
                    throw new ArgumentException("提前量必须是整数分钟。");
                return 0;
            }
            Console.Error.WriteLine(Usage);
        }
        catch (Exception error) when (error is IOException or SqliteException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(error.Message);
        }
        return 1;
    }
}

[JsonSerializable(typeof(IReadOnlyList<CalendarEvent>))]
internal partial class CalendarReport : JsonSerializerContext;
