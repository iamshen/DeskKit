using System.Text;
using Microsoft.Data.Sqlite;

namespace DeskKit.Search;

public enum SearchCategory { All, Notes, Todos }

public readonly record struct SearchDocument(SearchCategory Category, string Id, string Title, string Body);

public readonly record struct SearchResult(SearchCategory Category, string Id, string Label);

public sealed class QuickSearchIndex : IDisposable
{
    private const int ResultLimit = 12;
    private readonly SqliteConnection database;

    public QuickSearchIndex(IEnumerable<SearchDocument> documents, CancellationToken cancellationToken = default)
    {
        database = new SqliteConnection("Data Source=:memory:;Pooling=False");
        try
        {
            database.Open();
            using var transaction = database.BeginTransaction();
            using var command = database.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "CREATE VIRTUAL TABLE items USING fts5(title,body,label UNINDEXED,kind UNINDEXED,id UNINDEXED,tokenize='trigram case_sensitive 1')";
            command.ExecuteNonQuery();
            command.CommandText = "INSERT INTO items (title,body,label,kind,id) VALUES($title,$body,$label,$kind,$id)";
            var title = command.Parameters.Add("$title", SqliteType.Text);
            var body = command.Parameters.Add("$body", SqliteType.Text);
            var label = command.Parameters.Add("$label", SqliteType.Text);
            var kind = command.Parameters.Add("$kind", SqliteType.Integer);
            var id = command.Parameters.Add("$id", SqliteType.Text);
            foreach (var document in documents)
            {
                cancellationToken.ThrowIfCancellationRequested();
                title.Value = Normalize(document.Title);
                body.Value = Normalize(document.Body);
                label.Value = Label(document);
                kind.Value = (int)document.Category;
                id.Value = document.Id;
                command.ExecuteNonQuery();
            }
            transaction.Commit();
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }

    public IReadOnlyList<SearchResult> Find(string query, SearchCategory category)
    {
        string literal = Normalize(query.Trim());
        if (literal.Length == 0 || literal.Contains('\0'))
            return [];

        bool shortQuery = literal.EnumerateRunes().Take(3).Count() < 3;
        using var command = database.CreateCommand();
        command.CommandText = shortQuery
            ? "SELECT kind,id,label FROM items WHERE (instr(title,$query)>0 OR instr(body,$query)>0) AND ($kind=0 OR kind=$kind) ORDER BY instr(title,$query)>0 DESC,rowid LIMIT $limit"
            : "SELECT kind,id,label FROM items WHERE items MATCH $query AND ($kind=0 OR kind=$kind) ORDER BY bm25(items,5,1),rowid LIMIT $limit";
        command.Parameters.AddWithValue("$query", shortQuery ? literal : "\"" + literal.Replace("\"", "\"\"") + "\"");
        command.Parameters.AddWithValue("$kind", (int)category);
        command.Parameters.AddWithValue("$limit", ResultLimit);
        using var rows = command.ExecuteReader();
        List<SearchResult> results = [];
        while (rows.Read())
            results.Add(new((SearchCategory)rows.GetInt32(0), rows.GetString(1), rows.GetString(2)));
        return results;
    }

    public void Dispose() => database.Dispose();

    private static string Normalize(string text) => text.ToUpperInvariant();

    private static string Label(SearchDocument document)
    {
        string content = string.IsNullOrWhiteSpace(document.Title) ? document.Body.Trim() : document.Title.Trim();
        int lineBreak = content.AsSpan().IndexOfAny('\r', '\n');
        if (lineBreak >= 0)
            content = content[..lineBreak];
        return content.Length == 0 ? "无标题" : content;
    }
}
