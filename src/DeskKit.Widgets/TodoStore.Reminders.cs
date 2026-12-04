using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed record DueTodoReminder(string Id, string Content, long DueAt, bool Dialog);

public sealed partial class TodoStore
{
    internal const string ReminderSchema = """
        CREATE TABLE IF NOT EXISTS todo_reminder_receipts (
            task_id TEXT NOT NULL, due_at INTEGER NOT NULL,
            PRIMARY KEY(task_id,due_at)
        );
        """;

    public IReadOnlyList<DueTodoReminder> DueReminders(long now)
    {
        string path = WidgetDatabase.PathAt(dataDirectory);
        if (!File.Exists(path)) return [];
        using var connection = WidgetDatabase.OpenReadOnly(path);
        using var snapshot = connection.BeginTransaction(deferred: true);
        using var query = connection.CreateCommand();
        query.Transaction = snapshot;
        if (!WidgetDatabase.HasTable(query, "todos")) return [];
        string dialog = WidgetDatabase.HasTable(query, "todo_dialog_reminders")
            ? "EXISTS (SELECT 1 FROM todo_dialog_reminders dialog WHERE dialog.task_id=todos.id)" : "0";
        string receipt = WidgetDatabase.HasTable(query, "todo_reminder_receipts")
            ? "AND NOT EXISTS (SELECT 1 FROM todo_reminder_receipts r WHERE r.task_id=todos.id AND r.due_at=todos.due_date)" : "";
        query.CommandText = $"""
            SELECT id,content,due_date,{dialog} FROM todos
            WHERE coalesce(is_completed,0)=0 AND due_date BETWEEN $minimum AND $now
              {receipt}
            ORDER BY due_date,created_at,rowid;
            """;
        query.Parameters.AddWithValue("$minimum", DateTimeOffset.MinValue.ToUnixTimeSeconds());
        query.Parameters.AddWithValue("$now", now);
        using var rows = query.ExecuteReader();
        List<DueTodoReminder> due = [];
        while (rows.Read())
            due.Add(new(rows.GetString(0), rows.GetString(1), rows.GetInt64(2), rows.GetBoolean(3)));
        return due;
    }

    public void MarkRemindersDelivered(IReadOnlyList<DueTodoReminder> reminders)
    {
        using var connection = WidgetDatabase.Open(dataDirectory, ReminderSchema);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT OR IGNORE INTO todo_reminder_receipts(task_id,due_at) VALUES ($id,$due);";
        var id = command.Parameters.Add("$id", SqliteType.Text);
        var due = command.Parameters.Add("$due", SqliteType.Integer);
        foreach (var reminder in reminders)
        {
            id.Value = reminder.Id;
            due.Value = reminder.DueAt;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}
