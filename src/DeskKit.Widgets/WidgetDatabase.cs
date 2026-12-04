using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

internal static class WidgetDatabase
{
    internal static string PathAt(string dataDirectory) => Path.GetFullPath(Path.Combine(dataDirectory, "deskkit.db"));

    internal static SqliteConnection OpenReadOnly(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    internal static bool HasTable(SqliteCommand query, string table)
    {
        query.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_schema WHERE name=$name COLLATE NOCASE AND type IN ('table','view'))";
        query.Parameters.AddWithValue("$name", table);
        try { return (long)query.ExecuteScalar()! != 0; }
        finally { query.Parameters.Clear(); }
    }

    internal static SqliteConnection Open(string dataDirectory, string ddl)
    {
        Directory.CreateDirectory(dataDirectory);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = PathAt(dataDirectory),
            Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            using var schema = connection.CreateCommand();
            schema.CommandText = ddl;
            schema.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
