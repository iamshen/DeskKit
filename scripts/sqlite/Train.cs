#:property TargetFramework=net11.0-windows
#:property PublishAot=false
#:project ../../src/DeskKit.Widgets/DeskKit.Widgets.csproj
#:project ../../src/DeskKit.Search/DeskKit.Search.csproj
using DeskKit.Search;
using DeskKit.Widgets;

// Exercise production queries against synthetic data only. No shell or user profile access.
var scratch = Directory.CreateTempSubdirectory("DeskKit-sqlite-");
try
{
    string data = scratch.CreateSubdirectory("data").FullName;
    string files = scratch.CreateSubdirectory("files").FullName;
    string cache = scratch.CreateSubdirectory("cache").FullName;
    for (int i = 0; i < 12; i++)
        File.WriteAllText(Path.Combine(files, $"report-{i}.txt"), "");

    var notes = new NoteStore(data);
    var todos = new TodoStore(data);
    var calendar = new CalendarStore(data);
    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    string id = notes.Create("会议便签", "Agenda");
    todos.Add(TodoStore.DefaultList, "项目待办");
    calendar.Add("Calendar", now + 3600, now + 7200);
    if (notes.List().Count != 1 || !notes.Edit(id, "会议便签", "Notes") ||
        WidgetReminderSources.EarliestPossibleReminder(Path.Combine(data, "deskkit.db")) != now + 2700 ||
        notes.FindActive(id) is null || todos.List(TodoStore.DefaultList).Count != 1 ||
        calendar.List(now, now + 86400).Count != 1 || todos.Upcoming(now, now + 86400).Count != 0)
        throw new InvalidDataException("SQLite widget training failed.");

    var apps = Enumerable.Range(1, 200).Select(i =>
        new SearchDocument(SearchCategory.Applications, $"app-{i}", $"程序 {i}", $"Application {i}"));
    for (int pass = 0; pass < 2; pass++)
    {
        var documents = WidgetSearchSource.Read(data).Select(item =>
            new SearchDocument(item.IsNote ? SearchCategory.Notes : SearchCategory.Todos,
                item.Id, item.Title, item.Content));
        using var search = new QuickSearchIndex(documents.Concat(apps));
        using var local = new LocalFileIndex(cache, [files], CancellationToken.None);
        if (search.Find("会议", SearchCategory.All).Count != 1 ||
            search.Find("待办", SearchCategory.Todos).Count != 1 ||
            search.Find("会议便签", SearchCategory.All).Count != 1 ||
            local.Find("re").Count == 0 || local.Find("report").Count == 0)
            throw new InvalidDataException("SQLite search training failed.");
    }
}
finally
{
    scratch.Delete(recursive: true);
}
