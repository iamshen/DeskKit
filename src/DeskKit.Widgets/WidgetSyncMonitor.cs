using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DeskKit.Widgets;

public sealed class WidgetSyncMonitor(string dataDirectory, Action? pendingImport = null) : IDisposable
{
    private FolderWatch? watch;

    public void Configure(string? folder)
    {
        if (string.Equals(folder, watch?.Folder, StringComparison.OrdinalIgnoreCase))
            return;
        watch?.Dispose();
        watch = folder is not null && Path.IsPathFullyQualified(folder) ? new(new WidgetSync(dataDirectory), folder, pendingImport) : null;
    }

    public void Dispose()
    {
        watch?.Dispose();
        watch = null;
    }

    private sealed class FolderWatch : IDisposable
    {
        private readonly WidgetSync sync;
        private readonly Action? pendingImport;
        private readonly System.Threading.Timer timer;
        private readonly CancellationTokenSource lifetime = new();
        private readonly CancellationToken stopping;
        private readonly object gate = new();
        private FileSystemWatcher? parent, contents;
        private bool reset;
        private int running, retries;

        public string Folder { get; }

        public FolderWatch(WidgetSync sync, string folder, Action? pendingImport)
        {
            this.sync = sync;
            this.pendingImport = pendingImport;
            Folder = folder;
            stopping = lifetime.Token;
            timer = new(_ => Refresh());
            Schedule(0);
        }

        private void Changed(object sender, FileSystemEventArgs args)
        {
            lock (gate)
                if (ReferenceEquals(sender, parent))
                    reset = true;
            Schedule(250);
        }

        private void WatchError(object sender, ErrorEventArgs args)
        {
            lock (gate) reset = true;
            Schedule(1000);
        }

        private void Schedule(int milliseconds)
        {
            lock (gate)
                if (!stopping.IsCancellationRequested)
                    timer.Change(milliseconds, Timeout.Infinite);
        }

        private FileSystemWatcher Watch(string path, string filter, NotifyFilters events)
        {
            var watcher = new FileSystemWatcher(path, filter) { NotifyFilter = events };
            try
            {
                watcher.Created += Changed;
                watcher.Changed += Changed;
                watcher.Deleted += Changed;
                watcher.Renamed += Changed;
                watcher.Error += WatchError;
                watcher.EnableRaisingEvents = true;
                return watcher;
            }
            catch
            {
                watcher.Dispose();
                throw;
            }
        }

        private bool Bind()
        {
            lock (gate)
            {
                if (stopping.IsCancellationRequested)
                    return false;
                bool present = Directory.Exists(Folder);
                if (reset || !present)
                {
                    contents?.Dispose();
                    parent?.Dispose();
                    contents = parent = null;
                    reset = false;
                }
                if (!present)
                {
                    Schedule(5000);
                    return false;
                }
                string shared = WidgetSync.VerifyFolder(Folder);
                parent ??= Watch(Folder, WidgetSync.SharedFolder, NotifyFilters.DirectoryName);
                if (!Directory.Exists(shared))
                {
                    contents?.Dispose();
                    contents = null;
                    return false;
                }
                contents ??= Watch(shared, "snapshot-*.zip", NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size);
                return true;
            }
        }

        private void Refresh()
        {
            if (Interlocked.Exchange(ref running, 1) != 0)
            {
                Schedule(250);
                return;
            }
            try
            {
                if (Bind() && sync.Observe(Folder, stopping) == WidgetSyncResult.PendingImport &&
                    !stopping.IsCancellationRequested)
                    pendingImport?.Invoke();
                retries = 0;
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
                SqliteException or JsonException or ArgumentException or InvalidOperationException)
            {
                System.Diagnostics.Debug.WriteLine(error.Message);
                if (++retries <= 3)
                    Schedule(2000);
            }
            finally { Volatile.Write(ref running, 0); }
        }

        public void Dispose()
        {
            lock (gate)
            {
                lifetime.Cancel();
                timer.Dispose();
                contents?.Dispose();
                parent?.Dispose();
                lifetime.Dispose();
            }
        }
    }
}
