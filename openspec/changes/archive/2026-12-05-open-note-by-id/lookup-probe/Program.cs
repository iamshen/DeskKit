using System.Diagnostics;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

const string targetId = "selected-note";
const int neighbors = 12000;
string directory = Path.Combine(Path.GetTempPath(), "DeskKitNoteLookup", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
try
{
    var store = new NoteStore(directory);
    Require(store.FindActive("missing") is null, "An empty database returned a note");
    using (var db = new SqliteConnection("Data Source=" + Path.Combine(directory, "deskkit.db") + ";Pooling=False"))
    {
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO notes(id,title,content_markdown,image_paths,pinned_display,
              pos_x,pos_y,width,height,color_preset,font_size,opacity,is_topmost,is_collapsed,edge_auto_hide,is_deleted,created_at,updated_at)
            VALUES
              ('legacy',NULL,'old body',NULL,NULL,10,20,320,240,NULL,NULL,NULL,NULL,NULL,NULL,NULL,1,1),
              ('removed','deleted','retained body','["images/keep.png"]',NULL,10,20,320,240,
                'warm_yellow',14,0.95,0,0,0,1,2,2),
              ($target,'selected','target body','["images/z.png","images/a.png"]','test display',31,42,411,283,
                'mint_green',19,0.66,1,1,1,0,50000,50000)
            """;
        command.Parameters.AddWithValue("$target", targetId);
        Require(command.ExecuteNonQuery() == 3, "Fixture row count differed");

        command.CommandText = """
            EXPLAIN QUERY PLAN
            SELECT id,coalesce(title,''),content_markdown,coalesce(image_paths,'[]'),pinned_display,pos_x,pos_y,width,height,
              coalesce(color_preset,'warm_yellow'),coalesce(font_size,14),coalesce(opacity,0.95),
              coalesce(is_topmost,0),coalesce(is_collapsed,0),coalesce(edge_auto_hide,0)
            FROM notes WHERE id=$target AND coalesce(is_deleted,0)=0
            """;
        using (var plan = command.ExecuteReader())
        {
            Require(plan.Read(), "Missing SQLite query plan");
            string detail = plan.GetString(3);
            Require(detail.Contains("SEARCH notes USING INDEX sqlite_autoindex_notes_1 (id=?)", StringComparison.Ordinal), detail);
            Console.WriteLine(detail);
        }

        var legacy = store.FindActive("legacy");
        Require(legacy is { Title: "", Markdown: "old body", Images.Length: 0, ColorPreset: "warm_yellow",
            FontSize: 14, Opacity: 0.95, Topmost: false, Collapsed: false, EdgeAutoHide: false, Deleted: false,
            Bounds: { Display: null, X: 10, Y: 20, Width: 320, Height: 240 } }, "Legacy null defaults changed");
        Require(store.FindActive("removed") is null, "A deleted row was returned");
        Require(store.List(deleted: true).Select(note => note.Id).SequenceEqual(new[] { "removed" }),
            "Recycle-bin listing changed");
        Require(store.SetDeleted("removed", false), "Restore failed");
        Require(store.FindActive("removed") is { Markdown: "retained body" } restored &&
            restored.Images.SequenceEqual(new[] { "images/keep.png" }), "Restored note lost a retained image");
        Require(store.SetDeleted("removed", true), "Second soft deletion failed");

        command.Parameters.Clear();
        command.CommandText = """
            INSERT INTO notes(id,title,content_markdown,image_paths,pos_x,pos_y,width,height,created_at,updated_at)
            VALUES($id,$title,$body,'["images/first.png","images/second.png","images/third.png"]',10,20,320,240,$time,$time)
            """;
        var id = command.Parameters.Add("$id", SqliteType.Text);
        var title = command.Parameters.Add("$title", SqliteType.Text);
        command.Parameters.AddWithValue("$body", new string('文', 512));
        var created = command.Parameters.Add("$time", SqliteType.Integer);
        using var transaction = db.BeginTransaction();
        command.Transaction = transaction;
        for (int i = 0; i < neighbors; i++)
        {
            id.Value = $"note-{i:D5}";
            title.Value = $"文件便签 {i:D5}";
            created.Value = i + 3;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    var all = store.List();
    Require(all.Count == neighbors + 2 && all[0].Id == "legacy" && all[^1].Id == targetId,
        "Full enumeration order changed");
    var selected = store.FindActive(targetId) ?? throw new InvalidOperationException("Missing selected record");
    Require(selected.Images.SequenceEqual(new[] { "images/z.png", "images/a.png" }) &&
        (selected with { Images = all[^1].Images }) == all[^1], "Projection or image order differed");
    Require(store.FindActive("SELECTED-NOTE") is null, "ID matching lost exact case");
    Require(store.FindActive("unknown") is null, "Missing ID returned a result");
    Console.WriteLine($"PASS {all.Count} active rows, image ordering, exact ID, missing/deleted, restore and legacy defaults");

    Func<DesktopNote?> eager = () => store.List().FirstOrDefault(note => note.Id == targetId);
    Func<DesktopNote?> point = () => store.FindActive(targetId);
    Require(eager()?.Id == targetId && point()?.Id == targetId, "Warm-up returned the wrong row");
    for (int round = 1; round <= 5; round++)
    {
        if (round % 2 == 1)
        {
            Measure(round, "full-list", eager);
            Measure(round, "point", point);
        }
        else
        {
            Measure(round, "point", point);
            Measure(round, "full-list", eager);
        }
    }
}
finally
{
    Directory.Delete(directory, recursive: true);
}

static void Measure(int round, string mode, Func<DesktopNote?> read)
{
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    var result = read();
    double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Require(result?.Id == targetId, "Measured lookup returned the wrong record");
    Console.WriteLine(FormattableString.Invariant($"round={round} mode={mode} allocated_bytes={allocated} elapsed_ms={elapsed:F3}"));
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
