using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed partial class TodoStore
{
    public bool SetCompleted(string id, bool completed)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (completed)
            AddSuccessor(id, connection, transaction);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE todos SET is_completed=$done,
            completed_at=CASE WHEN $done=0 THEN NULL ELSE coalesce(completed_at,unixepoch()) END WHERE id=$id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$done", completed);
        bool found = command.ExecuteNonQuery() == 1;
        transaction.Commit();
        return found;
    }

    private static void AddSuccessor(string id, SqliteConnection connection, SqliteTransaction transaction)
    {
        using var candidate = connection.CreateCommand();
        candidate.Transaction = transaction;
        candidate.CommandText = """
            SELECT due_date,repeat_rule,(SELECT month_day FROM todo_monthly_anchors WHERE task_id=$id) FROM todos
            WHERE id=$id AND coalesce(is_completed,0)=0 AND due_date IS NOT NULL
              AND repeat_rule IN ('daily','weekdays','weekly','monthly')
              AND NOT EXISTS (SELECT 1 FROM todo_repeat_links WHERE task_id=$id);
            """;
        candidate.Parameters.AddWithValue("$id", id);
        DateTimeOffset? next;
        int day = 0;
        using (var row = candidate.ExecuteReader())
        {
            if (!row.Read() || ReadDue(row, 0) is not DateTimeOffset due)
                return;
            var repeat = TodoRecurrence.Read(row.GetString(1));
            if (repeat == TodoRepeat.Monthly)
                day = row.IsDBNull(2) ? due.ToLocalTime().Day : Math.Clamp(row.GetInt32(2), 1, 31);
            next = TodoRecurrence.Next(repeat, due, DateTimeOffset.UtcNow, TimeZoneInfo.Local, day);
        }
        if (next is null)
            return;

        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO todos(id,list_name,content,priority,due_date,repeat_rule,created_at)
            SELECT $next,list_name,content,priority,$due,repeat_rule,unixepoch() FROM todos WHERE id=$id;
            INSERT INTO todo_repeat_links(task_id,successor_id) VALUES ($id,$next);
            INSERT INTO todo_dialog_reminders(task_id) SELECT $next FROM todo_dialog_reminders WHERE task_id=$id;
            INSERT INTO todo_monthly_anchors(task_id,month_day) SELECT $next,$day WHERE $day > 0;
            """;
        insert.Parameters.AddWithValue("$id", id);
        insert.Parameters.AddWithValue("$next", Guid.NewGuid().ToString("N"));
        insert.Parameters.AddWithValue("$due", next.Value.ToUnixTimeSeconds());
        insert.Parameters.AddWithValue("$day", day);
        insert.ExecuteNonQuery();
    }
}
