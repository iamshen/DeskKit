using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.Host.Desktop;

public sealed class IconRecovery : IDisposable
{
    private const string WatchArgument = "--watch-icon-recovery";
    private const int SnapshotVersion = 1;
    private const int StagingCleanupLimit = 32;
    private const int SnapshotSize = sizeof(int) + 16 + sizeof(int) + sizeof(long) + sizeof(byte);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);
    private static readonly NamedWaitHandleOptions LocalUser = new() { CurrentUserOnly = true, CurrentSessionOnly = true };
    private static readonly NamedWaitHandleOptions GlobalUser = new() { CurrentUserOnly = true, CurrentSessionOnly = false };

    private readonly string? snapshotPath;
    private readonly Guid token;
    private readonly Process watcher;
    private EventWaitHandle? release;

    private IconRecovery(string? snapshotPath, Guid token, Process watcher, EventWaitHandle release)
    {
        this.snapshotPath = snapshotPath;
        this.token = token;
        this.watcher = watcher;
        this.release = release;
    }

    public static void RepairPending(string cacheDirectory)
    {
        using var recoveryLock = RecoveryLock.Acquire();
        string path = GetSnapshotPath(cacheDirectory);
        RepairStoppedOwner(path);
        CleanupStaging(path);
    }

    public static IconRecovery? TakeOver(string cacheDirectory) => Start(cacheDirectory, measureOnly: false);

    public static IconRecovery? MeasureWatchdog(string cacheDirectory) => Start(cacheDirectory, measureOnly: true);

    private static IconRecovery? Start(string cacheDirectory, bool measureOnly)
    {
        using var recoveryLock = RecoveryLock.Acquire();
        var path = GetSnapshotPath(cacheDirectory);
        if (measureOnly)
        {
            if (File.Exists(path) || !File.Exists(Path.Combine(AppContext.BaseDirectory, "DeskKit.Guard.exe")))
                throw new IOException("组合测量需要原生守护和没有恢复快照的临时便携目录。");
        }
        else
            RepairStoppedOwner(path);

        if (DesktopManager.CheckForClose() || (!measureOnly && !DesktopIconPreference.CanTakeOver()))
        {
            return null;
        }

        using var owner = Process.GetCurrentProcess();
        var snapshot = new Snapshot(Guid.NewGuid(), owner.Id, owner.StartTime.ToUniversalTime().Ticks, OriginalHidden: false);
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, GetEventName(snapshot.Token, "Ready"), LocalUser);
        var releaseEvent = new EventWaitHandle(false, EventResetMode.ManualReset, GetEventName(snapshot.Token, "Released"), LocalUser);
        Process? watchdog = null;

        try
        {
            if (!measureOnly) WriteSnapshot(path, snapshot);
            try
            {
                watchdog = StartWatchdog(cacheDirectory, snapshot);
                using var watchdogExit = new ProcessExitWait(watchdog);
                if (WaitHandle.WaitAny([ready, watchdogExit], WaitLimit) != 0 || watchdog.HasExited)
                {
                    throw new IOException("桌面图标恢复守护进程未确认监视宿主。");
                }
            }
            catch
            {
                // The Shell preference has not been modified by this owner.
                if (!measureOnly) File.Delete(path);
                releaseEvent.Set();
                throw;
            }

            try
            {
                if (DesktopManager.CheckForClose())
                {
                    if (!measureOnly) File.Delete(path);
                    ReleaseWatchdog(watchdog, releaseEvent);
                    watchdog.Dispose();
                    releaseEvent.Dispose();
                    return null;
                }

                if (!measureOnly) DesktopIconPreference.Apply(hidden: true);
            }
            catch
            {
                if (!measureOnly) Restore(path, snapshot);
                releaseEvent.Set();
                throw;
            }

            return new IconRecovery(measureOnly ? null : path, snapshot.Token, watchdog, releaseEvent);
        }
        catch
        {
            watchdog?.Dispose();
            releaseEvent.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        using var releaseEvent = Interlocked.Exchange(ref release, null);
        if (releaseEvent is null)
        {
            return;
        }

        using (watcher)
        {
            if (snapshotPath is not null)
            {
                using var recoveryLock = RecoveryLock.Acquire();
                RestoreOwnedSnapshot(snapshotPath, token);
            }

            ReleaseWatchdog(watcher, releaseEvent);
        }
    }

    private static void ReleaseWatchdog(Process watcher, EventWaitHandle releaseEvent)
    {
        releaseEvent.Set();
        if (!watcher.WaitForExit((int)WaitLimit.TotalMilliseconds))
        {
            throw new IOException("桌面图标恢复守护进程未按时退出。");
        }
    }

    public static bool TryRunWatchdog(string[] args, out int exitCode)
    {
        exitCode = 1;
        if (args.Length == 0 || args[0] != WatchArgument)
        {
            return false;
        }

        if (args.Length != 5 || !Path.IsPathFullyQualified(args[1]) ||
            !Guid.TryParseExact(args[2], "N", out var ownerToken) ||
            !int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out var ownerId) || ownerId <= 0 ||
            !long.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out var created) || created <= 0)
        {
            return true;
        }

        try
        {
            using var owner = OpenOwner(ownerId, created);
            var path = GetSnapshotPath(args[1]);
            if (owner is not null)
            {
                var snapshot = ReadSnapshot(path);
                if (snapshot is null || snapshot.Token != ownerToken ||
                    snapshot.OwnerId != ownerId || snapshot.OwnerCreated != created)
                {
                    return true;
                }

                using var releaseEvent = EventWaitHandle.OpenExisting(GetEventName(ownerToken, "Released"), LocalUser);
                using var ownerExit = new ProcessExitWait(owner);
                using (var ready = EventWaitHandle.OpenExisting(GetEventName(ownerToken, "Ready"), LocalUser))
                {
                    ready.Set();
                }

                if (WaitHandle.WaitAny([releaseEvent, ownerExit]) == 0)
                {
                    exitCode = 0;
                    return true;
                }
            }

            using var recoveryLock = RecoveryLock.Acquire();
            if (ReadSnapshot(path) is { } current && current.Token == ownerToken &&
                current.OwnerId == ownerId && current.OwnerCreated == created)
            {
                Restore(path, current);
            }
            exitCode = 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or
                                          Win32Exception or WaitHandleCannotBeOpenedException)
        {
            // A failed restore leaves its snapshot for the next startup.
        }

        return true;
    }

    private static Process StartWatchdog(string cacheDirectory, Snapshot snapshot)
    {
        var executable = Environment.ProcessPath ?? throw new IOException("无法定位 DeskKit 守护进程入口。");
        string helper = Path.Combine(AppContext.BaseDirectory, "DeskKit.Guard.exe");
        var start = new ProcessStartInfo(File.Exists(helper) ? helper : executable) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(WatchArgument);
        start.ArgumentList.Add(cacheDirectory);
        start.ArgumentList.Add(snapshot.Token.ToString("N"));
        start.ArgumentList.Add(snapshot.OwnerId.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(snapshot.OwnerCreated.ToString(CultureInfo.InvariantCulture));
        return Process.Start(start) ?? throw new IOException("无法启动桌面图标恢复守护进程。");
    }

    private static Process? OpenOwner(int id, long created)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            return null;
        }

        try
        {
            _ = process.SafeHandle;
            if (!process.HasExited && process.StartTime.ToUniversalTime().Ticks == created)
            {
                return process;
            }
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
        }
        catch
        {
            process.Dispose();
            throw;
        }

        process.Dispose();
        return null;
    }

    private static void RepairStoppedOwner(string path)
    {
        if (ReadSnapshot(path) is not { } snapshot)
        {
            return;
        }

        using var owner = OpenOwner(snapshot.OwnerId, snapshot.OwnerCreated);
        if (owner is not null)
        {
            throw new IOException("仍有 DeskKit 实例持有原生桌面图标。");
        }

        Restore(path, snapshot);
    }

    private static void RestoreOwnedSnapshot(string path, Guid token)
    {
        if (ReadSnapshot(path) is { } snapshot && snapshot.Token == token)
        {
            Restore(path, snapshot);
        }
    }

    private static void Restore(string path, Snapshot snapshot)
    {
        DesktopIconPreference.Apply(snapshot.OriginalHidden);
        File.Delete(path);
    }

    private static string GetSnapshotPath(string cacheDirectory)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var sid = identity.User?.Value ?? throw new IOException("无法确定当前 Windows 用户。");
        return Path.Combine(cacheDirectory, $"icon-recovery-{sid}.bin");
    }

    private static string GetEventName(Guid token, string state) => $"DeskKit_IconRecovery{state}_{token:N}";

    private static Snapshot? ReadSnapshot(string path)
    {
        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (FileNotFoundException)
        {
            return null;
        }

        using var reader = new BinaryReader(stream);
        if (stream.Length != SnapshotSize || reader.ReadInt32() != SnapshotVersion)
        {
            throw new IOException("原生桌面图标恢复快照格式无效，已保留原记录。");
        }

        var snapshot = new Snapshot(new Guid(reader.ReadBytes(16)), reader.ReadInt32(), reader.ReadInt64(), reader.ReadBoolean());
        if (snapshot.Token == Guid.Empty || snapshot.OwnerId <= 0 || snapshot.OwnerCreated <= 0)
        {
            throw new IOException("原生桌面图标恢复快照的所有权无效，已保留原记录。");
        }

        return snapshot;
    }

    private static void WriteSnapshot(string path, Snapshot snapshot)
    {
        string temporary = $"{path}.{snapshot.Token:N}.tmp";
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(SnapshotVersion);
                writer.Write(snapshot.Token.ToByteArray());
                writer.Write(snapshot.OwnerId);
                writer.Write(snapshot.OwnerCreated);
                writer.Write(snapshot.OriginalHidden);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            TryDeleteStaging(temporary);
            throw;
        }
    }

    private static void CleanupStaging(string path)
    {
        // A crashed writer may have left unpublished staging files. Only inspect this user's names.
        TryDeleteStaging(path + ".tmp");
        string prefix = Path.GetFileName(path) + ".";
        try
        {
            foreach (string file in Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(path)!).Take(StagingCleanupLimit))
            {
                ReadOnlySpan<char> name = Path.GetFileName(file.AsSpan());
                if (name.Length == prefix.Length + 32 + 4 &&
                    name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) &&
                    Guid.TryParseExact(name.Slice(prefix.Length, 32), "N", out _))
                    TryDeleteStaging(file);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The new snapshot has its own name and does not depend on stale file cleanup.
        }
    }

    private static void TryDeleteStaging(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Do not let an unavailable staging file hide a publication failure.
        }
    }

    private sealed record Snapshot(Guid Token, int OwnerId, long OwnerCreated, bool OriginalHidden);

    private sealed class ProcessExitWait : WaitHandle
    {
        public ProcessExitWait(Process process)
        {
            // The caller keeps the Process alive until this non-owning wait is disposed.
            SafeWaitHandle = new SafeWaitHandle(process.SafeHandle.DangerousGetHandle(), ownsHandle: false);
        }
    }

    private sealed class RecoveryLock(Mutex mutex) : IDisposable
    {
        public static RecoveryLock Acquire()
        {
            var mutex = new Mutex(false, "DeskKit_IconRecovery", GlobalUser, out _);
            try
            {
                if (!mutex.WaitOne(WaitLimit))
                {
                    throw new IOException("等待原生桌面图标恢复超时。");
                }
            }
            catch (AbandonedMutexException)
            {
                // The previous owner died while holding the lock. Inspect its snapshot.
            }
            catch
            {
                mutex.Dispose();
                throw;
            }

            return new RecoveryLock(mutex);
        }

        public void Dispose()
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }
}
