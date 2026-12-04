using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed record TodoItem(string Id, string ListName, string Content, bool Completed)
{
    [JsonIgnore]
    public int Priority { get; init; } = 1;
}

public sealed class TodoStore(string dataDirectory)
{
    public const string DefaultList = "default";

    private SqliteConnection Open() => WidgetDatabase.Open(dataDirectory, """
                CREATE TABLE IF NOT EXISTS todos (
                    id TEXT PRIMARY KEY NOT NULL, list_name TEXT DEFAULT 'default', content TEXT NOT NULL,
                    is_completed INTEGER DEFAULT 0, priority INTEGER DEFAULT 1, due_date INTEGER,
                    repeat_rule TEXT, created_at INTEGER NOT NULL, completed_at INTEGER
                );
                """);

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

    public bool SetCompleted(string id, bool completed)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE todos SET is_completed=$done,
            completed_at=CASE WHEN $done=0 THEN NULL ELSE coalesce(completed_at,unixepoch()) END WHERE id=$id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$done", completed);
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<TodoItem> List(string list)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id,list_name,content,coalesce(is_completed,0),coalesce(priority,1) FROM todos WHERE list_name=$list
            ORDER BY coalesce(is_completed,0),coalesce(priority,1) DESC,created_at,rowid;
            """;
        command.Parameters.AddWithValue("$list", list);
        using var rows = command.ExecuteReader();
        List<TodoItem> result = [];
        while (rows.Read())
            result.Add(new(rows.GetString(0), rows.GetString(1), rows.GetString(2), rows.GetBoolean(3)) { Priority = rows.GetInt32(4) });
        return result;
    }
}
