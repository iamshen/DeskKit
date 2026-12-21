using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal static class NotePictureWorker
{
    internal const string Switch = "--read-note-picture";
    private const int MaxDimension = 2048;
    private static readonly SemaphoreSlim ActiveReader = new(1);

    public static async Task<NotePicture> ReadAsync(string path, int width, int height, CancellationToken token)
    {
        await ActiveReader.WaitAsync(token).ConfigureAwait(false);
        try { return await ExchangeAsync(path, width, height, token).ConfigureAwait(false); }
        finally { ActiveReader.Release(); }
    }

    private static async Task<NotePicture> ExchangeAsync(string path, int width, int height, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string executable = Environment.ProcessPath ?? throw new IOException("找不到图片读取器入口。");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            // The reply uses BaseStream. Avoid resolving the console code page for the unused text reader.
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "DeskKit.dll"));
        start.ArgumentList.Add(Switch);
        start.ArgumentList.Add(path);
        start.ArgumentList.Add(width.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(height.ToString(CultureInfo.InvariantCulture));

        using var child = Process.Start(start) ?? throw new IOException("无法运行图片读取器。");
        using Stream pipe = child.StandardOutput.BaseStream;
        Task<NotePicture> transfer = Task.Run(() => ReadReply(pipe, width, height));
        try
        {
            NotePicture result = await transfer.WaitAsync(token).ConfigureAwait(false);
            await child.WaitForExitAsync(token).ConfigureAwait(false);
            if (child.ExitCode != 0)
                throw new IOException("图片读取器未能解码原图。");
            return result;
        }
        finally
        {
            // Only the host holds the input writer. Closing it cancels even a decoder in native WIC code.
            child.StandardInput.Close();
            // Keep the gate until the worker and the pending output read have both finished.
            if (!child.HasExited)
                await child.WaitForExitAsync().ConfigureAwait(false);
            try { await transfer.ConfigureAwait(false); }
            catch (IOException) { }
            catch (InvalidDataException) { }
        }
    }

    private static NotePicture ReadReply(Stream stream, int requestedWidth, int requestedHeight)
    {
        using var header = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int width = header.ReadInt32();
        int height = header.ReadInt32();
        if (width < 1 || width > Math.Clamp(requestedWidth, 1, MaxDimension) ||
            height < 1 || height > Math.Clamp(requestedHeight, 1, MaxDimension))
            throw new InvalidDataException("无效的图片读取器尺寸。");
        var pixels = new byte[width * height * 4];
        stream.ReadExactly(pixels);
        return new(width, height, pixels);
    }

    internal static int Run(string path, string requestedWidth, string requestedHeight)
    {
        if (!Path.IsPathFullyQualified(path) || !int.TryParse(requestedWidth, out int width) ||
            !int.TryParse(requestedHeight, out int height))
            return 2;

        if (!Console.IsInputRedirected)
            return 2;
        var owner = new Thread(ExitWhenHostDisconnects) { IsBackground = true };
        owner.Start();
        try
        {
            return DesktopUiThread.Run(() =>
            {
                NotePicture picture = NotePicture.Read(path, width, height);
                using var reply = new BinaryWriter(Console.OpenStandardOutput());
                reply.Write(picture.Width);
                reply.Write(picture.Height);
                reply.Write(picture.Bgra);
                return 0;
            });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                                            COMException or Win32Exception or InvalidDataException or ArgumentException)
        {
            return 1;
        }
    }

    private static void ExitWhenHostDisconnects()
    {
        try
        {
            using Stream owner = Console.OpenStandardInput();
            while (owner.ReadByte() != -1) { }
        }
        catch (IOException) { }
        Environment.Exit(1);
    }
}
