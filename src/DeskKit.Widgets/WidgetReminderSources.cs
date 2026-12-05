using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public static class WidgetReminderSources
{
    public static long EarliestPossibleReminder(string database)
    {
        using var connection = WidgetDatabase.OpenReadOnly(database);
        using var snapshot = connection.BeginTransaction(deferred: true);
        using var query = connection.CreateCommand();
        query.Transaction = snapshot;

        long calendar = long.MaxValue;
        if (WidgetDatabase.HasTable(query, "calendar_events"))
        {
            // Later occurrences of a recurring event cannot precede its original reminder.
            query.CommandText = "SELECT MIN(start_at - coalesce(remind_before_minutes,15)*60) FROM calendar_events";
            calendar = ReadMinimum(query);
        }

        if (!WidgetDatabase.HasTable(query, "todos")) return calendar;
        query.CommandText = "SELECT MIN(due_date) FROM todos WHERE coalesce(is_completed,0)=0 AND due_date IS NOT NULL";
        return Math.Min(calendar, ReadMinimum(query));
    }

    private static long ReadMinimum(SqliteCommand query) => query.ExecuteScalar() switch
    {
        long value => value,
        DBNull => long.MaxValue,
        _ => long.MinValue
    };
}
