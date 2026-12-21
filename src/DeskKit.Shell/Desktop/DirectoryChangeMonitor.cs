using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using DeskKit.Core.Desktop;

namespace DeskKit.Shell.Desktop;

public sealed class DirectoryChangeMonitor : IDisposable
{
    private static readonly TimeSpan MergeWindow = TimeSpan.FromMilliseconds(100);

    private readonly object gate = new();
    private readonly List<FileSystemWatcher> watchers = [];
    private readonly HashSet<DirectorySource> pending = [];
    private readonly HashSet<DirectorySource> ready = [];
    private readonly Channel<byte> signal = Channel.CreateBounded<byte>(1);
    private readonly Timer timer;
    private readonly Action<IReadOnlyList<DirectorySource>>? batchStarting;
    private readonly Action<string, string?>? iconHint;
    private long batchStarted;
    private bool hinted;
    private bool disposed;

    public DirectoryChangeMonitor(IEnumerable<DirectorySource> sources, Action<IReadOnlyList<DirectorySource>>? batchStarting = null,
        Action<string, string?>? iconHint = null)
    {
        this.batchStarting = batchStarting;
        this.iconHint = iconHint;
        timer = new Timer(_ => PublishBatch());
        try
        {
            var roots = sources.Select(source => source with
            {
                Path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source.Path))
            }).GroupBy(source => source.Path, StringComparer.OrdinalIgnoreCase);

            foreach (var root in roots)
            {
                StartWatcher(root.Key, root.DistinctBy(source => source.Kind).ToArray());
            }

            if (watchers.Count == 0)
            {
                signal.Writer.TryComplete();
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Returns batches of roots to re-enumerate. Consume from a single reader.</summary>
    public async IAsyncEnumerable<DirectorySource[]> ReadChangesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var _ in signal.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            DirectorySource[] batch;
            lock (gate)
            {
                batch = [.. ready];
                ready.Clear();
            }

            if (batch.Length != 0)
            {
                yield return batch;
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            timer.Dispose();
            signal.Writer.TryComplete();
        }

        foreach (var watcher in watchers)
        {
            watcher.Dispose();
        }
    }

    private void StartWatcher(string path, DirectorySource[] sources)
    {
        var watcher = new FileSystemWatcher(path)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite |
                           NotifyFilters.Size | NotifyFilters.Attributes
        };
        watchers.Add(watcher);
        bool mapped = iconHint is not null && sources.Any(source => source.Kind == DirectorySourceKind.Mapped);
        watcher.Created += (_, args) => QueueBatch(sources, mapped ? args.FullPath : null);
        watcher.Deleted += (_, _) => QueueBatch(sources);
        watcher.Changed += (_, _) => QueueBatch(sources);
        watcher.Renamed += (_, args) => QueueBatch(sources, mapped ? args.FullPath : null, mapped ? args.OldFullPath : null);
        watcher.Error += (_, error) =>
        {
            if (error.GetException() is InternalBufferOverflowException)
            {
                QueueBatch(sources);
            }
            else
            {
                signal.Writer.TryComplete(new IOException($"无法继续监听目录“{path}”。", error.GetException()));
            }
        };
        watcher.EnableRaisingEvents = true;
    }

    private void QueueBatch(DirectorySource[] sources, string? arrived = null, string? oldPath = null)
    {
        List<DirectorySource>? affected = null;
        bool sendHint;
        lock (gate)
        {
            if (disposed)
                return;

            if (pending.Count == 0)
            {
                batchStarted = Stopwatch.GetTimestamp();
                timer.Change(MergeWindow, Timeout.InfiniteTimeSpan);
            }
            foreach (DirectorySource source in sources)
            {
                if (pending.Add(source) && batchStarting is not null)
                    (affected ??= []).Add(source);
            }
            sendHint = iconHint is not null && arrived is not null && !hinted;
            hinted |= sendHint;
        }

        if (affected is not null)
            batchStarting!(affected);
        if (sendHint)
            iconHint!(arrived!, oldPath);
    }

    private void PublishBatch()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            // A coarse timer can fire before the monotonic merge deadline.
            TimeSpan remaining = MergeWindow - Stopwatch.GetElapsedTime(batchStarted);
            if (remaining > TimeSpan.Zero)
            {
                timer.Change((int)Math.Ceiling(remaining.TotalMilliseconds), Timeout.Infinite);
                return;
            }

            ready.UnionWith(pending);
            pending.Clear();
            hinted = false;
            signal.Writer.TryWrite(0);
        }
    }
}
