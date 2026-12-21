using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal static class RecentShellCommand
{
    internal const string Switch = "--read-system-recent";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    internal static async Task<RecentDocument[]> ReadAsync(string directory, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!Directory.Exists(directory))
            return [];

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(Timeout);
        Process? child = null;
        try
        {
            string executable = Environment.ProcessPath ?? throw new IOException("无法找到当前程序。");
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true,
                StandardInputEncoding = Encoding.UTF8,
                StandardOutputEncoding = Encoding.UTF8,
            };
            if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DeskKit.dll"));
            start.ArgumentList.Add(Switch);
            child = Process.Start(start) ?? throw new IOException("无法启动系统最近文档读取器。");

            var input = child.StandardInput;
            // Own both pipes even when writing fails before the writer can close normally.
            using var inputPipe = input.BaseStream;
            using var outputPipe = child.StandardOutput.BaseStream;
            await input.WriteLineAsync(directory.AsMemory(), deadline.Token).ConfigureAwait(false);
            input.Close();
            var documents = await JsonSerializer.DeserializeAsync(outputPipe,
                RecentDocumentJson.Default.RecentDocumentArray, deadline.Token).ConfigureAwait(false);
            await child.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
            return child.ExitCode == 0 ? documents ?? [] : [];
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return []; }
        catch (Exception error) when (error is IOException or Win32Exception or JsonException)
        {
            token.ThrowIfCancellationRequested();
            return [];
        }
        finally
        {
            if (child is not null)
            {
                try
                {
                    if (!child.HasExited)
                        child.Kill();
                }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
                finally { child.Dispose(); }
            }
        }
    }

    internal static int RunWorker()
    {
        // Keep a deadline in the child as well, including when a caller exits before cancelling.
        using var stopping = new CancellationTokenSource(Timeout);
        try
        {
            return Task.Run(() => ReadAndWrite(stopping.Token)).WaitAsync(stopping.Token).GetAwaiter().GetResult();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return 1;
        }
    }

    private static int ReadAndWrite(CancellationToken token)
    {
        using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        if (input.ReadLine() is not { } directory || !Path.IsPathFullyQualified(directory))
            return 2;
        RecentDocument[] documents = RecentShortcuts.Read(directory, token)
            .Select(item => new RecentDocument(item.TargetPath, item.UnixMilliseconds)).ToArray();
        using var output = Console.OpenStandardOutput();
        JsonSerializer.Serialize(output, documents, RecentDocumentJson.Default.RecentDocumentArray);
        return 0;
    }
}
