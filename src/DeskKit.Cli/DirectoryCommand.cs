using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeskKit.Core.Desktop;
using DeskKit.Shell.Desktop;

namespace DeskKit.Cli;

internal static class DirectoryCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
            var sources = args.Length == 1
                ? DirectoryCatalog.GetDesktopSources()
                : args.Skip(1).Select(path => new DirectorySource(DirectorySourceKind.Mapped,
                    Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))))
                    .DistinctBy(source => source.Path, StringComparer.OrdinalIgnoreCase).ToArray();

            if (args[0] is "--watch-desktop" or "--watch-directory")
            {
                await WatchAsync(sources);
            }
            else
            {
                WriteSnapshots(sources, "snapshot");
            }

            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"无法读取或监听目录。{exception.Message}");
            return 2;
        }
    }

    private static async Task WatchAsync(DirectorySource[] sources)
    {
        using var stopping = new CancellationTokenSource();
        using var monitor = new DirectoryChangeMonitor(sources);
        void StopWatching(object? sender, ConsoleCancelEventArgs args)
        {
            args.Cancel = true;
            stopping.Cancel();
        }

        Console.CancelKeyPress += StopWatching;
        try
        {
            WriteSnapshots(sources, "snapshot");
            await foreach (var changed in monitor.ReadChangesAsync(stopping.Token))
            {
                WriteSnapshots(changed, "changed");
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
        finally
        {
            Console.CancelKeyPress -= StopWatching;
        }
    }

    private static void WriteSnapshots(DirectorySource[] sources, string type)
    {
        foreach (var source in sources)
        {
            var snapshot = new DirectorySnapshot(type, source, DirectoryCatalog.Read(source));
            Console.WriteLine(JsonSerializer.Serialize(snapshot, DirectoryCommandJson.Default.DirectorySnapshot));
        }
    }
}

internal sealed record DirectorySnapshot(string Type, DirectorySource Source, DirectoryEntry[] Entries);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(DirectorySnapshot))]
internal partial class DirectoryCommandJson : JsonSerializerContext;
