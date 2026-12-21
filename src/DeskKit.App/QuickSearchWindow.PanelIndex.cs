using DeskKit.Core.Storage;
using DeskKit.Search;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed partial class QuickSearchWindow
{
    private static async Task<QuickSearchIndex> BuildPanelIndex(string dataDirectory, string cacheDirectory, bool preview,
        CancellationToken token)
    {
        string recent = preview ? Path.Combine(dataDirectory, "Recent") :
            WindowsKnownFolder.Get(Environment.SpecialFolder.Recent, Environment.SpecialFolderOption.DoNotVerify);
        RecentDocument[] fromWindows = await RecentShellCommand.ReadAsync(recent, token).ConfigureAwait(false);
        return new QuickSearchIndex(PanelDocuments(dataDirectory, cacheDirectory, preview, fromWindows, token), token);
    }

    private static IEnumerable<SearchDocument> PanelDocuments(string dataDirectory, string cacheDirectory, bool preview,
        RecentDocument[] fromWindows, CancellationToken token)
    {
        foreach (var document in WidgetSearchSource.Read(dataDirectory, token))
            yield return new(document.IsNote ? SearchCategory.Notes : SearchCategory.Todos, document.Id, document.Title, document.Content);

        string[] programs = preview ? [Path.Combine(dataDirectory, "Programs"), Path.Combine(dataDirectory, "CommonPrograms")] :
        [
            WindowsKnownFolder.Get(Environment.SpecialFolder.Programs, Environment.SpecialFolderOption.DoNotVerify),
            WindowsKnownFolder.Get(Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolderOption.DoNotVerify)
        ];
        foreach (var document in ApplicationShortcuts.Read(programs, token))
            yield return document;
        foreach (var document in RecentDocumentHistory.Search(cacheDirectory, fromWindows))
            yield return document;
    }
}
