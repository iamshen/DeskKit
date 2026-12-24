using System.Diagnostics;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const nuint UpdateTimer = 0xCE14;
    private const uint UpdateCommand = 61;
    private string? updateCache;

    public void EnableUpdates(string cache)
    {
        updateCache = cache;
        SetTimer(window, UpdateTimer, 60_000, 0);
    }

    private void CheckUpdates(bool manual)
    {
        if (updateCache == null) return;
        try
        {
            // Run outside the product directory so the installer can replace the CLI too.
            string worker = Path.Combine(updateCache, "DeskKit.Update.exe");
            Directory.CreateDirectory(updateCache);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "deskkit-cli.exe"), worker, true);
            using var process = Process.Start(new ProcessStartInfo(worker)
            {
                CreateNoWindow = true,
                WorkingDirectory = updateCache,
                ArgumentList = { "--check-update", Environment.ProcessId.ToString(), window.ToString(), manual ? "manual" : "auto" }
            });
        }
        catch (Exception)
        {
            if (manual) WindowIcon.Prompt(window, "DeskKit", "无法启动更新程序", "更新程序可能正在运行，请稍后重试。", warning: true);
        }
    }
}
