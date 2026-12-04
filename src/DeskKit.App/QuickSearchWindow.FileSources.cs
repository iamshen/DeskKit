using DeskKit.Search;

namespace DeskKit.App;

internal sealed partial class QuickSearchWindow
{
    private string activeFileQuery = string.Empty;
    private CancellationTokenSource? requestCancellation;
    private Task<IReadOnlyList<SearchResult>?>? queryingFiles;
    private IReadOnlyList<SearchResult>? everythingResults;

    private void EnsurePathQuery(string query)
    {
        if (query == activeFileQuery)
            return;
        CancelPathQuery();
        activeFileQuery = query;
        everythingResults = null;
        if (query.Length == 0)
            return;

        if (!preferEverything || SetTimer(hwnd, 1, 25, 0) == 0)
        {
            StartLocalScan();
            return;
        }

        requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token);
        CancellationToken token = requestCancellation.Token;
        queryingFiles = Task.Run(async () =>
        {
            await Task.Delay(65, token).ConfigureAwait(false);
            return EverythingIpc.Find(query, token, everythingInstance);
        }, token);
    }

    private bool FinishEverything()
    {
        if (queryingFiles is not { IsCompleted: true } request)
            return false;
        if (request.IsCompletedSuccessfully)
            everythingResults = request.Result;
        else
            _ = request.Exception;
        CancelPathQuery();
        if (everythingResults is null)
            StartLocalScan();
        return true;
    }

    private void StartLocalScan()
    {
        if (files is not null || scanning is not null || fileSearchFailed)
            return;
        if (SetTimer(hwnd, 1, 25, 0) == 0)
        {
            fileSearchFailed = true;
            return;
        }

        CancellationToken token = stopping.Token;
        scanning = Task.Factory.StartNew(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            return new LocalFileIndex(cacheDirectory, FileSearchRoots.Read(dataDirectory), token);
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private void CancelPathQuery()
    {
        requestCancellation?.Cancel();
        requestCancellation?.Dispose();
        requestCancellation = null;
        if (queryingFiles is { } previous)
            _ = previous.ContinueWith(static task => _ = task.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        queryingFiles = null;
    }
}
