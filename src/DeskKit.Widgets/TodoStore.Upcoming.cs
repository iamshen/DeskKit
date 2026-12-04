using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed partial class TodoStore
{
    public IReadOnlyList<(long DueAt, string Content)> Upcoming(long start, long end)
    {
        string path = WidgetDatabase.PathAt(dataDirectory);
        if (!File.Exists(path))
            return [];
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        connection.Open();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT 1 FROM sqlite_schema WHERE type='table' AND name='todos'";
        if (query.ExecuteScalar() is null)
            return [];
        query.CommandText = """
            SELECT due_date,content FROM todos
            WHERE coalesce(is_completed,0)=0 AND due_date >= $start AND due_date < $end
            ORDER BY due_date, coalesce(priority,1) DESC, rowid;
            """;
        query.Parameters.AddWithValue("$start", start);
        query.Parameters.AddWithValue("$end", end);
        using var rows = query.ExecuteReader();
        List<(long, string)> result = [];
        while (rows.Read())
            result.Add((rows.GetInt64(0), rows.GetString(1)));
        return result;
    }
}
