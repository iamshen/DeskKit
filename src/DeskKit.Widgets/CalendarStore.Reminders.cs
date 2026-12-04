using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed partial class CalendarStore
{
    internal const string ReceiptSchema = """
        CREATE TABLE IF NOT EXISTS calendar_reminder_receipts (
            event_id TEXT NOT NULL, instance_start INTEGER NOT NULL,
            PRIMARY KEY(event_id,instance_start)
        );
        """;

    public IReadOnlyList<CalendarEvent> DueReminders(long from, long until)
    {
        if (!File.Exists(Path.Combine(dataDirectory, "deskkit.db"))) return [];
        using var connection = WidgetDatabase.Open(dataDirectory, Schema + ReceiptSchema);
        using var query = connection.CreateCommand();
        query.CommandText = """
            SELECT id,title,start_at,end_at,coalesce(remind_before_minutes,15),
                   coalesce(remind_type,'toast'),repeat_rule,coalesce(color_tag,'work')
            FROM calendar_events
            WHERE start_at < $until + coalesce(remind_before_minutes,15)*60
            AND (start_at >= $from + coalesce(remind_before_minutes,15)*60
                 OR repeat_rule IN ('daily','weekly','monthly','yearly'))
            """;
        query.Parameters.AddWithValue("$from", from);
        query.Parameters.AddWithValue("$until", until);
        List<CalendarEvent> candidates = [];
        using (var reader = query.ExecuteReader())
        {
            while (reader.Read())
            {
                var item = ReadEvent(reader);
                long lead = item.RemindBeforeMinutes * 60L;
                List<CalendarEvent> instances = [];
                CalendarRecurrence.Append(instances, item, from + lead, until + lead);
                foreach (var instance in instances)
                    if (instance.StartAt >= from + lead) candidates.Add(instance);
            }
        }
        using var seen = connection.CreateCommand();
        seen.CommandText = "SELECT 1 FROM calendar_reminder_receipts WHERE event_id=$id AND instance_start=$start";
        var id = seen.Parameters.Add("$id", SqliteType.Text);
        var start = seen.Parameters.Add("$start", SqliteType.Integer);
        candidates.RemoveAll(item =>
        {
            id.Value = item.Id;
            start.Value = item.StartAt;
            return seen.ExecuteScalar() is not null;
        });
        return candidates;
    }

    public void MarkReminderDelivered(CalendarEvent item)
    {
        using var connection = WidgetDatabase.Open(dataDirectory, ReceiptSchema);
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO calendar_reminder_receipts VALUES ($id,$start)";
        command.Parameters.AddWithValue("$id", item.Id);
        command.Parameters.AddWithValue("$start", item.StartAt);
        command.ExecuteNonQuery();
    }

    private static CalendarEvent ReadEvent(SqliteDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetInt64(2), reader.GetInt64(3),
            reader.GetInt32(4), reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetString(7));
}
