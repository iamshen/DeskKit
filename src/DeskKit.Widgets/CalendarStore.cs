namespace DeskKit.Widgets;

public sealed record CalendarEvent(string Id, string Title, long StartAt, long EndAt, int RemindBeforeMinutes,
    string RemindType, string? RepeatRule, string ColorTag);

public sealed class CalendarStore(string dataDirectory)
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS calendar_events (
            id TEXT PRIMARY KEY NOT NULL, title TEXT NOT NULL, start_at INTEGER NOT NULL,
            end_at INTEGER NOT NULL, remind_before_minutes INTEGER DEFAULT 15,
            remind_type TEXT DEFAULT 'toast', repeat_rule TEXT, color_tag TEXT DEFAULT 'work',
            created_at INTEGER NOT NULL
        );
        """;

    public string Add(string title, long start, long end, int minutes = 15, string reminder = "toast",
        string? repeatRule = null, string color = "work")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ValidateRange(start, end);
        if (minutes < 0 || reminder is not ("toast" or "dialog") ||
            color is not ("work" or "personal" or "meeting" or "important"))
            throw new ArgumentException("日程提醒或颜色设置无效。");

        using var connection = WidgetDatabase.Open(dataDirectory, Schema);
        using var command = connection.CreateCommand();
        string id = Guid.NewGuid().ToString("N");
        command.CommandText = """
            INSERT INTO calendar_events(id,title,start_at,end_at,remind_before_minutes,remind_type,repeat_rule,color_tag,created_at)
            VALUES($id,$title,$start,$end,$minutes,$type,$repeat,$color,$now)
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$title", title.Trim());
        command.Parameters.AddWithValue("$start", start);
        command.Parameters.AddWithValue("$end", end);
        command.Parameters.AddWithValue("$minutes", minutes);
        command.Parameters.AddWithValue("$type", reminder);
        command.Parameters.AddWithValue("$repeat", (object?)repeatRule ?? DBNull.Value);
        command.Parameters.AddWithValue("$color", color);
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        command.ExecuteNonQuery();
        return id;
    }

    public IReadOnlyList<CalendarEvent> List(long start, long end)
    {
        ValidateRange(start, end);
        using var connection = WidgetDatabase.Open(dataDirectory, Schema);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id,title,start_at,end_at,coalesce(remind_before_minutes,15),
                coalesce(remind_type,'toast'),repeat_rule,coalesce(color_tag,'work')
            FROM calendar_events WHERE start_at < $end AND (end_at > $start OR repeat_rule IN ('daily','weekly','monthly','yearly'))
            """;
        command.Parameters.AddWithValue("$start", start);
        command.Parameters.AddWithValue("$end", end);
        using var reader = command.ExecuteReader();
        List<CalendarEvent> events = [];
        while (reader.Read())
            CalendarRecurrence.Append(events, new(reader.GetString(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt64(3),
                reader.GetInt32(4), reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetString(7)), start, end);
        events.Sort((left, right) =>
        {
            int byStart = left.StartAt.CompareTo(right.StartAt);
            return byStart != 0 ? byStart : string.CompareOrdinal(left.Id, right.Id);
        });
        return events;
    }

    private static void ValidateRange(long start, long end)
    {
        DateTimeOffset.FromUnixTimeSeconds(start);
        DateTimeOffset.FromUnixTimeSeconds(end);
        if (end <= start)
            throw new ArgumentException("结束时间必须晚于开始时间。");
    }
}
