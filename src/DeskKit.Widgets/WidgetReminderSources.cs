using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public static class WidgetReminderSources
{
    public static bool Exists(string database)
    {
        using var connection = WidgetDatabase.OpenReadOnly(database);
        using var snapshot = connection.BeginTransaction(deferred: true);
        using var query = connection.CreateCommand();
        query.Transaction = snapshot;

        if (WidgetDatabase.HasTable(query, "calendar_events"))
        {
            query.CommandText = "SELECT EXISTS(SELECT 1 FROM calendar_events)";
            if ((long)query.ExecuteScalar()! != 0) return true;
        }

        if (!WidgetDatabase.HasTable(query, "todos")) return false;
        query.CommandText = """
            SELECT EXISTS(SELECT 1 FROM todos WHERE coalesce(is_completed,0)=0 AND due_date IS NOT NULL)
            """;
        return (long)query.ExecuteScalar()! != 0;
    }
}
