using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

internal static class WidgetDatabase
{
    internal static string PathAt(string dataDirectory) => Path.GetFullPath(Path.Combine(dataDirectory, "deskkit.db"));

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
