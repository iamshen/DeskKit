using DeskKit.Widgets;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text.Json;

string store = Path.Combine(Path.GetTempPath(), "DeskKit-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(store);
    var calendar = new CalendarStore(store);
    var todo = new TodoStore(store);
    long dayStart = new DateTimeOffset(2026, 4, 6, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    long dayEnd = dayStart + 86400;
    long futureStart = dayStart + 1, futureEnd = dayStart + 7 * 86400;
    for (int i = 0; i < 12; i++)
    {
        long starts = dayStart + 1800 * (i + 1);
        calendar.Add("calendar " + i, starts, starts + 1200, repeatRule: i % 3 == 0 ? "daily" : null);
        string id = todo.Add(TodoStore.DefaultList, "todo " + i);
        todo.Edit(id, "todo " + i, 1, DateTimeOffset.FromUnixTimeSeconds(starts));
    }

    (int Day, int Agenda, int Tasks) Read(bool day, bool soon)
    {
#if CANDIDATE
        var rows = calendar.ReadAgenda(day ? (dayStart, dayEnd) : null, soon ? (futureStart, futureEnd) : null);
        return (rows.Day.Count, rows.Upcoming.Count, rows.Todos.Count);
#else
        return (day ? calendar.List(dayStart, dayEnd).Count : 0,
            soon ? calendar.List(futureStart, futureEnd).Count : 0, soon ? todo.Upcoming(futureStart, futureEnd).Count : 0);
#endif
    }

    foreach (var stage in new[] { ("day",true,false), ("upcoming",false,true), ("day+upcoming",true,true) })
    {
        var expected = (stage.Item2 ? 12 : 0, stage.Item3 ? 36 : 0, stage.Item3 ? 12 : 0);
        for (int i=0;i<30;i++)
            if (Read(stage.Item2,stage.Item3) != expected) throw new Exception($"Unexpected agenda counts {Read(stage.Item2,stage.Item3)}");
        SQLiteMemory.ResetPeak(1);
        long startAlloc = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i=0;i<300;i++)
            if (Read(stage.Item2,stage.Item3) != expected) throw new Exception("Data mismatch during measurement");
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long allocation = GC.GetAllocatedBytesForCurrentThread() - startAlloc;
        Console.WriteLine(JsonSerializer.Serialize(new { stage = stage.Item1, operations = 300,
            allocated_per = Math.Round(allocation/300.0, 2), sqlite_peak = SQLiteMemory.ResetPeak(0),
            operation_ms = Math.Round(ms/300.0, 4) }));
    }
#if CANDIDATE
    string absent = Path.Combine(store, "missing");
    var blank = new CalendarStore(absent).ReadAgenda((dayStart,dayEnd),(futureStart,futureEnd));
    if (Directory.Exists(absent) || blank.Day.Count != 0 || blank.Upcoming.Count != 0 || blank.Todos.Count != 0)
        throw new Exception("Absent data directory was modified by the read path");
#endif
}
finally
{
    if (Directory.Exists(store)) Directory.Delete(store, recursive:true);
}

static class SQLiteMemory
{
    [DllImport("e_sqlite3", EntryPoint = "sqlite3_memory_highwater")]
    public static extern long ResetPeak(int reset);
}
