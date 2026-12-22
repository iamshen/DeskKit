using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const int RebuildId = 110, RebuildStatusId = 111;
    private const nuint RebuildTimer = 42;
    private CancellationTokenSource? rebuildCancellation;
    private Task? indexRebuild;

    private void StartIndexRebuild(nint hwnd)
    {
        if (search is null || indexRebuild is not null)
            return;
        if (SetTimer(hwnd, RebuildTimer, 75, 0) == 0)
            throw new Win32Exception();

        rebuildCancellation = new CancellationTokenSource();
        indexRebuild = search.RebuildIndex(rebuildCancellation.Token);
        EnableWindow(GetDlgItem(hwnd, RebuildId), false);
        SetWindowTextW(GetDlgItem(hwnd, RebuildStatusId), "正在重建已保存目录的索引…");
    }

    private void FinishIndexRebuild(nint hwnd)
    {
        if (indexRebuild is not { IsCompleted: true } task)
            return;
        KillTimer(hwnd, RebuildTimer);
        EnableWindow(GetDlgItem(hwnd, RebuildId), true);
        nint status = GetDlgItem(hwnd, RebuildStatusId);
        try
        {
            task.GetAwaiter().GetResult();
            SetWindowTextW(status, "本地索引已重建。");
        }
        catch (Exception error) when (IsSettingsError(error) || error is OperationCanceledException)
        {
            SetWindowTextW(status, "本地索引重建未完成。");
            WindowIcon.Message(hwnd, error.Message, "重建本地索引", 0x10);
        }
        finally { CancelIndexRebuild(); }
    }

    private void CancelIndexRebuild()
    {
        rebuildCancellation?.Cancel();
        rebuildCancellation?.Dispose();
        rebuildCancellation = null;
        if (indexRebuild is { } task)
            _ = task.ContinueWith(static pending => _ = pending.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        indexRebuild = null;
    }

    [DllImport("user32")] private static extern nuint SetTimer(nint window, nuint id, uint milliseconds, nint callback);
    [DllImport("user32")] private static extern bool KillTimer(nint window, nuint id);
    [DllImport("user32")] private static extern bool EnableWindow(nint window, bool enabled);
}
