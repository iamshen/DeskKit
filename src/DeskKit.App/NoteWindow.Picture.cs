using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class NoteWindow
{
    private const uint PictureReadyMessage = 0x807D;
    private static long pictureToken;
    private PictureRequest? pictureRequest;

    private sealed record PictureRequest(PictureSource Source, nuint Token, CancellationTokenSource Stop, Task<NotePicture> Picture);

    private void StartPicture(PictureSource source)
    {
        var stop = new CancellationTokenSource();
        var token = stop.Token;
        var running = Task.Run(() => NotePictureWorker.ReadAsync(source.Path, source.Width, source.Height, token), token);
        var next = new PictureRequest(source, (nuint)Interlocked.Increment(ref pictureToken), stop, running);
        pictureRequest = next;
        var target = (Window: window, Key: next.Token);
        _ = running.ContinueWith(t =>
        {
            _ = t.Exception;
            if (!token.IsCancellationRequested)
                PostMessageW(target.Window, PictureReadyMessage, target.Key, 0);
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void StopPicture()
    {
        if (pictureRequest is not { } previous)
            return;
        pictureRequest = null;
        _ = RetirePictureAsync(previous);
    }

    private static async Task RetirePictureAsync(PictureRequest previous)
    {
        using (previous.Stop)
        {
            await previous.Stop.CancelAsync().ConfigureAwait(false);
            try { await previous.Picture.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception error) when (IsOperationError(error)) { }
        }
    }

    private void CompletePicture(nuint token)
    {
        if (pictureRequest is not { } pending || token != pending.Token || !pending.Picture.IsCompleted)
            return;

        pictureRequest = null;
        using (pending.Stop)
        {
            try
            {
                PictureSource? current = CurrentPictureSource();
                if (current == pending.Source)
                {
                    picture = pending.Picture.GetAwaiter().GetResult();
                    pictureSource = pending.Source;
                }
                else if (current is { } updated)
                    StartPicture(updated);
            }
            catch (Exception error) when (IsOperationError(error)) { }
        }
        UpdatePictureCaption();
    }

    private PictureSource? CurrentPictureSource()
    {
        if (note.Collapsed || images.Count == 0 || !GetClientRect(image, out Rect bounds))
            return null;
        var file = new FileInfo(OriginalPath(images[imageIndex]));
        return new(file.FullName, file.Length, file.LastWriteTimeUtc,
            bounds.Right - 8, bounds.Bottom - 8, GetDpiForWindow(window));
    }

    private void UpdatePictureCaption()
    {
        var caption = enlarged ? "返回正文" : $"查看图片 {imageIndex + 1}/{images.Count}";
        if (picture is null && !enlarged)
            caption = pictureRequest is null ? "图片不可用" : "正在读取图片…";
        SetWindowTextW(image, caption);
        InvalidateRect(image, 0, true);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint window, uint message, nuint wParam, nint lParam);
}
