using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed record TodoItem(string Id, string ListName, string Content, bool Completed)
{
    [JsonIgnore]
    public int Priority { get; init; } = 1;
    [JsonIgnore]
    public DateTimeOffset? DueAt { get; init; }
    [JsonIgnore]
    public TodoRepeat Repeat { get; init; }
    [JsonIgnore]
    public bool ReminderDialog { get; init; }
}

public enum TodoView { All, Today, Completed, List }

public sealed partial class TodoStore(string dataDirectory)
{
    public const string DefaultList = "default";

    internal const string Schema = """
                CREATE TABLE IF NOT EXISTS todos (
                    id TEXT PRIMARY KEY NOT NULL, list_name TEXT DEFAULT 'default', content TEXT NOT NULL,
                    is_completed INTEGER DEFAULT 0, priority INTEGER DEFAULT 1, due_date INTEGER,
                    repeat_rule TEXT, created_at INTEGER NOT NULL, completed_at INTEGER
                );
                CREATE TABLE IF NOT EXISTS todo_lists (name TEXT PRIMARY KEY NOT NULL);
                CREATE TABLE IF NOT EXISTS todo_dialog_reminders (task_id TEXT PRIMARY KEY NOT NULL);
                CREATE TABLE IF NOT EXISTS todo_repeat_links (
                    task_id TEXT PRIMARY KEY NOT NULL, successor_id TEXT NOT NULL UNIQUE
                );
                CREATE TABLE IF NOT EXISTS todo_monthly_anchors (task_id TEXT PRIMARY KEY NOT NULL, month_day INTEGER NOT NULL);
                """;

    private SqliteConnection Open(string additionalSchema = "") => WidgetDatabase.Open(dataDirectory, Schema + additionalSchema);

    public string Add(string list, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(list);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        string id = Guid.NewGuid().ToString("N");
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO todos(id,list_name,content,created_at) VALUES($id,$list,$content,unixepoch());";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$list", list);
        command.Parameters.AddWithValue("$content", content);
        command.ExecuteNonQuery();
        return id;
    }

    public bool Edit(string id, string content, int priority, DateTimeOffset? dueAt, TodoRepeat repeat = TodoRepeat.None,
        bool reminderDialog = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentOutOfRangeException.ThrowIfLessThan(priority, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(priority, 3);
        if (repeat != TodoRepeat.None && dueAt is null)
            throw new ArgumentException("周期待办需要截止时间。", nameof(dueAt));
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM todo_monthly_anchors WHERE task_id=$id
              AND EXISTS (SELECT 1 FROM todos WHERE id=$id AND (due_date IS NOT $due OR repeat_rule IS NOT $repeat));
            UPDATE todos SET content=$content,priority=$priority,due_date=$due,repeat_rule=$repeat WHERE id=$id;
            SELECT changes();
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$content", content);
        command.Parameters.AddWithValue("$priority", priority);
        command.Parameters.AddWithValue("$due", (object?)dueAt?.ToUnixTimeSeconds() ?? DBNull.Value);
        command.Parameters.AddWithValue("$repeat", (object?)TodoRecurrence.Key(repeat) ?? DBNull.Value);
        bool found = (long)command.ExecuteScalar()! == 1;
        if (found)
        {
            command.CommandText = reminderDialog
                ? "INSERT OR IGNORE INTO todo_dialog_reminders(task_id) VALUES ($id)"
                : "DELETE FROM todo_dialog_reminders WHERE task_id=$id";
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        return found;
    }

    public IReadOnlyList<string> ListNames()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT name FROM todo_lists
            UNION SELECT list_name FROM todos WHERE list_name IS NOT NULL AND list_name <> ''
            UNION SELECT $default
            ORDER BY 1;
            """;
        command.Parameters.AddWithValue("$default", DefaultList);
        using var rows = command.ExecuteReader();
        List<string> names = [];
        while (rows.Read())
            names.Add(rows.GetString(0));
        return names;
    }

    public void CreateList(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO todo_lists(name) VALUES ($name)";
        command.Parameters.AddWithValue("$name", name);
        command.ExecuteNonQuery();
    }

    public bool Move(string id, string list)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(list);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var remember = connection.CreateCommand();
        remember.Transaction = transaction;
        remember.CommandText = """
            INSERT OR IGNORE INTO todo_lists(name)
            SELECT list_name FROM todos WHERE id=$id AND list_name IS NOT NULL AND list_name <> '';
            """;
        remember.Parameters.AddWithValue("$id", id);
        remember.ExecuteNonQuery();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE todos SET list_name=$list WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$list", list);
        bool moved = command.ExecuteNonQuery() == 1;
        transaction.Commit();
        return moved;
    }

    public IReadOnlyList<TodoItem> List(string list) => Read(TodoView.List, list);

    private const string ItemColumns = """
        todos.id,coalesce(nullif(todos.list_name,''),$default),todos.content,coalesce(todos.is_completed,0),
        coalesce(todos.priority,1),todos.due_date,todos.repeat_rule,
        EXISTS (SELECT 1 FROM todo_dialog_reminders dialog WHERE dialog.task_id=todos.id)
        """;
    private const string ViewFilter = """
        CASE $view
            WHEN 0 THEN 1
            WHEN 1 THEN due_date >= $day AND due_date < $next
            WHEN 2 THEN coalesce(is_completed,0)=1
            WHEN 3 THEN coalesce(nullif(list_name,''),$default)=$list
        END
        """;
    private const string ItemOrder = """
        ORDER BY coalesce(todos.is_completed,0),coalesce(todos.priority,1) DESC,todos.created_at,todos.rowid
        """;

    public IReadOnlyList<TodoItem> Read(TodoView view, string? list = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ItemColumns} FROM todos
            WHERE {ViewFilter}
            {ItemOrder};
            """;
        BindView(command, view, list);
        using var rows = command.ExecuteReader();
        List<TodoItem> result = [];
        while (rows.Read())
            result.Add(ReadItem(rows));
        return result;
    }

    public (IReadOnlyList<TodoItem> Items, int Completed, bool RevealCompleted) ReadFolded(
        TodoView view, string? list, string? revealId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        // Reuse a narrow scan for the summary and fetch full records only when visible.
        command.CommandText = $"""
            WITH matched AS MATERIALIZED (
                SELECT rowid AS item_rowid,coalesce(is_completed,0) AS completed FROM todos
                WHERE {ViewFilter}
            ), summary AS (
                SELECT count(*) FILTER (WHERE completed<>0) AS completed_count,
                    coalesce(max(completed<>0 AND item_rowid=(SELECT rowid FROM todos WHERE id=$reveal)),0) AS reveal
                FROM matched
            )
            SELECT {ItemColumns},summary.completed_count,summary.reveal
            FROM summary
            LEFT JOIN matched ON matched.completed=0 OR summary.reveal
            LEFT JOIN todos ON todos.rowid=matched.item_rowid
            {ItemOrder};
            """;
        BindView(command, view, list);
        command.Parameters.AddWithValue("$reveal", (object?)revealId ?? DBNull.Value);
        using var rows = command.ExecuteReader();
        // The aggregate provides one row even when the filter has no visible item.
        rows.Read();
        int completed = rows.GetInt32(8);
        bool reveal = rows.GetBoolean(9);
        List<TodoItem> result = [];
        do
        {
            if (!rows.IsDBNull(0))
                result.Add(ReadItem(rows));
        } while (rows.Read());
        return (result, completed, reveal);
    }

    private static void BindView(SqliteCommand command, TodoView view, string? list)
    {
        DateTime today = DateTime.Today;
        command.Parameters.AddWithValue("$view", (int)view);
        command.Parameters.AddWithValue("$default", DefaultList);
        command.Parameters.AddWithValue("$list", (object?)list ?? DBNull.Value);
        command.Parameters.AddWithValue("$day", new DateTimeOffset(today).ToUnixTimeSeconds());
        command.Parameters.AddWithValue("$next", new DateTimeOffset(today.AddDays(1)).ToUnixTimeSeconds());
    }

    private static TodoItem ReadItem(SqliteDataReader rows) =>
        new(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetBoolean(3))
        {
            Priority = rows.GetInt32(4),
            DueAt = ReadDue(rows, 5),
            Repeat = TodoRecurrence.Read(rows.IsDBNull(6) ? null : rows.GetString(6)),
            ReminderDialog = rows.GetBoolean(7)
        };

    private static DateTimeOffset? ReadDue(SqliteDataReader rows, int column)
    {
        long seconds = rows.IsDBNull(column) ? long.MinValue : rows.GetInt64(column);
        return seconds >= DateTimeOffset.MinValue.ToUnixTimeSeconds() && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
    }
}
