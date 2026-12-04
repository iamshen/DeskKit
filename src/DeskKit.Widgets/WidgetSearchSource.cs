using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public readonly record struct WidgetSearchDocument(bool IsNote, string Id, string Title, string Content);

public static class WidgetSearchSource
{
    public static IEnumerable<WidgetSearchDocument> Read(string dataDirectory, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        string path = WidgetDatabase.PathAt(dataDirectory);
        if (!File.Exists(path))
            yield break;

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 1
        }.ToString());
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: true);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT name FROM sqlite_schema WHERE type='table' AND name IN ('notes','todos')";
        bool hasNotes = false, hasTodos = false;
        using (var tables = command.ExecuteReader())
        {
            while (tables.Read())
            {
                if (tables.GetString(0) == "notes")
                    hasNotes = true;
                else
                    hasTodos = true;
            }
        }

        if (hasNotes)
        {
            token.ThrowIfCancellationRequested();
            command.CommandText = "SELECT id,coalesce(title,''),content_markdown FROM notes WHERE coalesce(is_deleted,0)=0 ORDER BY updated_at DESC,id";
            using var rows = command.ExecuteReader();
            while (rows.Read())
            {
                token.ThrowIfCancellationRequested();
                yield return new(true, rows.GetString(0), rows.GetString(1), rows.GetString(2));
            }
        }
        if (hasTodos)
        {
            token.ThrowIfCancellationRequested();
            command.CommandText = "SELECT id,content FROM todos WHERE list_name=$list ORDER BY created_at DESC,id";
            command.Parameters.AddWithValue("$list", TodoStore.DefaultList);
            using var rows = command.ExecuteReader();
            while (rows.Read())
            {
                token.ThrowIfCancellationRequested();
                yield return new(false, rows.GetString(0), string.Empty, rows.GetString(1));
            }
        }
    }
}
