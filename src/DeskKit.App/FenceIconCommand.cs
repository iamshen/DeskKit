using System.Diagnostics;
using DeskKit.Host.Rendering;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal static class FenceIconCommand
{
    internal const string Switch = "--read-fence-icons";
    private const int MaximumBatch = 256;
    // Process creates text wrappers even though the icon protocol uses only BaseStream.
    private static readonly System.Text.Encoding PipeEncoding = new System.Text.UTF8Encoding(false);
    private static readonly TimeSpan WorkerIdleTime = TimeSpan.FromMilliseconds(750);
    private static readonly SemaphoreSlim RequestGate = new(1);
    private static Process? worker;

    internal static async Task<IReadOnlyDictionary<string, FenceIconPixels?>> LoadAsync(string[] paths)
    {
        await RequestGate.WaitAsync().ConfigureAwait(false);
        return await LoadWhileHoldingGateAsync(paths).ConfigureAwait(false);
    }

    internal static Task<IReadOnlyDictionary<string, FenceIconPixels?>>? TryPrefetch(string path) => RequestGate.Wait(0)
        ? Task.Run(() => LoadWhileHoldingGateAsync([path])) : null;

    private static async Task<IReadOnlyDictionary<string, FenceIconPixels?>> LoadWhileHoldingGateAsync(string[] paths)
    {
        try
        {
            var icons = new Dictionary<string, FenceIconPixels?>(StringComparer.OrdinalIgnoreCase);
            foreach (string[] batch in paths.Chunk(MaximumBatch))
            {
                try
                {
                    foreach (var entry in await RequestAsync(batch).ConfigureAwait(false))
                        icons[entry.Key] = entry.Value;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or System.ComponentModel.Win32Exception or TimeoutException)
                {
                    // Leave the failed paths absent. A successfully reported missing icon has an explicit null value.
                }
            }
            return icons;
        }
        finally { RequestGate.Release(); }
    }

    private static async Task<Dictionary<string, FenceIconPixels?>> RequestAsync(string[] paths)
    {
        // The child can reach its idle deadline between checking HasExited and writing.
        bool reused = worker is { HasExited: false };
        try
        {
            return await ExchangeAsync(GetWorker(), paths).ConfigureAwait(false);
        }
        catch (IOException) when (reused)
        {
            StopWorker();
            return await ExchangeAsync(GetWorker(), paths).ConfigureAwait(false);
        }
    }

    private static Process GetWorker()
    {
        if (worker is { HasExited: false })
            return worker;
        if (worker is { } exited)
            ReleaseWorker(exited);

        string executable = Environment.ProcessPath ?? throw new IOException("找不到当前程序。");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            StandardInputEncoding = PipeEncoding, StandardOutputEncoding = PipeEncoding
        };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DeskKit.dll"));
        start.ArgumentList.Add(Switch);
        Process child = Process.Start(start) ?? throw new IOException("无法启动文件图标读取器。");
        worker = child;
        try
        {
            child.Exited += WorkerExited;
            child.EnableRaisingEvents = true;
            return child;
        }
        catch
        {
            StopWorker();
            throw;
        }
    }

    private static void WorkerExited(object? sender, EventArgs args) => _ = ReleaseExitedWorkerAsync((Process)sender!);

    private static async Task ReleaseExitedWorkerAsync(Process child)
    {
        await RequestGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (ReferenceEquals(worker, child))
                ReleaseWorker(child);
        }
        finally { RequestGate.Release(); }
    }

    private static async Task<Dictionary<string, FenceIconPixels?>> ExchangeAsync(Process child, string[] paths)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            Stream input = child.StandardInput.BaseStream;
            Stream output = child.StandardOutput.BaseStream;
            return await Task.Run(() =>
            {
                using var writer = new BinaryWriter(input, System.Text.Encoding.UTF8, leaveOpen: true);
                writer.Write(paths.Length);
                foreach (string path in paths)
                    writer.Write(path);
                writer.Flush();
                // The worker reads the full request before replying, so both pipes can be used in order.
                return ReadResponse(output, paths);
            }).WaitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            StopWorker();
            throw new TimeoutException("读取文件图标超时。");
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            StopWorker();
            throw;
        }
    }

    private static void StopWorker()
    {
        if (worker is not { } child)
            return;
        try
        {
            if (!child.HasExited)
                child.Kill();
        }
        catch (InvalidOperationException) when (child.HasExited) { }
        finally { ReleaseWorker(child); }
    }

    private static void ReleaseWorker(Process child)
    {
        worker = null;
        using (child)
        {
            child.Exited -= WorkerExited;
            using Stream input = child.StandardInput.BaseStream;
            using Stream output = child.StandardOutput.BaseStream;
        }
    }

    internal static Dictionary<string, FenceIconPixels?> ReadResponse(Stream source, string[] paths)
    {
        var result = new Dictionary<string, FenceIconPixels?>(StringComparer.OrdinalIgnoreCase);
        FenceIconPixels? previous = null;
        using var reader = new BinaryReader(source, System.Text.Encoding.UTF8, leaveOpen: true);
        foreach (string path in paths)
        {
            uint width = reader.ReadUInt32();
            uint height = reader.ReadUInt32();
            if (width == 0 && height == 0)
            {
                result[path] = null;
                continue;
            }
            int size = FenceIconPixels.ByteCount(width, height);
            if (size == 0)
                throw new InvalidDataException("文件图标尺寸无效。");
            byte[] pixels = reader.ReadBytes(size);
            if (pixels.Length != size)
                throw new EndOfStreamException();
            // Adjacent files often have identical shell icons. Keep each path's own cache key.
            if (previous is null || previous.Width != width || previous.Height != height ||
                !pixels.AsSpan().SequenceEqual(previous.Bgra))
                previous = new(width, height, pixels);
            result[path] = previous;
        }
        return result;
    }

    internal static int RunWorker()
    {
        try
        {
            using var reader = new BinaryReader(Console.OpenStandardInput());
            using var writer = new BinaryWriter(Console.OpenStandardOutput());
            using var decoder = new FenceIconDecoder();
            while (true)
            {
                int count = Task.Run(reader.ReadInt32).WaitAsync(WorkerIdleTime).GetAwaiter().GetResult();
                if (count is < 1 or > MaximumBatch)
                    return 2;

                // Read the whole request before writing a response to avoid filling both pipes.
                string[] paths = new string[count];
                for (int i = 0; i < count; i++)
                    paths[i] = reader.ReadString();
                foreach (string path in paths)
                {
                    using var icon = Path.IsPathFullyQualified(path) ? ShellFileIcon.Load(path) : null;
                    FenceIconPixels? pixels = icon is null ? null : decoder.Read(icon);
                    writer.Write(pixels?.Width ?? 0);
                    writer.Write(pixels?.Height ?? 0);
                    if (pixels is not null)
                        writer.Write(pixels.Bgra);
                }
                writer.Flush();
            }
        }
        catch (Exception error) when (error is TimeoutException or EndOfStreamException) { return 0; }
        catch (Exception error) when (error is IOException or System.Runtime.InteropServices.COMException) { return 1; }
    }
}
