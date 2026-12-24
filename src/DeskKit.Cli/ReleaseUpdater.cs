using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DeskKit.Cli;

internal static class ReleaseUpdater
{
    [DllImport("user32")]
    private static extern uint GetWindowThreadProcessId(nint window, out int pid);
    [DllImport("user32")]
    private static extern bool PostMessageW(nint window, uint message, nuint command, nint data);

    private static string Product(string file) =>
        "v" + FileVersionInfo.GetVersionInfo(file).ProductVersion?.Split('+')[0];

    internal static async Task<int> Run(string pidText, string handle, bool manual)
    {
        if (!int.TryParse(pidText, out int pid) || !nint.TryParse(handle, out var tray)) return 1;
        bool OwnsTray() => GetWindowThreadProcessId(tray, out int owner) != 0 && owner == pid;
        bool interactive = manual;
        string heading = "无法检查更新";
        string error = "请检查网络连接后重试。";
        string? stage = null;
        bool preserve = false;
        try
        {
            using var host = Process.GetProcessById(pid);
            if (!OwnsTray() || host.MainModule?.FileName is not { } app ||
                !Path.GetFileName(app).Equals("DeskKit.exe", StringComparison.OrdinalIgnoreCase)) return 1;
            string root = Path.GetDirectoryName(app)!;
            bool portable = File.Exists(Path.Combine(root, "portable.flag"));
            if (!portable && !root.Equals(Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "Programs", "DeskKit"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException();

            string current = Product(app);
            Version version = ReleasePackage.Parse(current) ?? throw new InvalidDataException();
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = ReleasePackage.Limit };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DeskKit-ReleaseUpdater");
            using var releases = JsonDocument.Parse(await client.GetByteArrayAsync(ReleasePackage.Feed));
            var update = ReleasePackage.Find(releases.RootElement, version, portable);
            if (host.HasExited || !OwnsTray()) return 0;
            if (update == null)
            {
                if (manual) WindowIcon.Prompt(0, "DeskKit 更新", "已是最新正式版", $"当前版本：{current}", information: true);
                return 0;
            }
            if (!WindowIcon.Prompt(0, "DeskKit 更新", "发现新正式版",
                $"当前版本：{current}\n目标版本：{update.Tag}\n\n下载并校验通过后，DeskKit 将自动重启。", "下载并升级", information: true)) return 0;

            interactive = true;
            heading = "更新包下载或校验失败";
            error = "未安装更新，请稍后重试。";
            var bytes = await client.GetByteArrayAsync(update.Url);
            update.Verify(bytes);
            stage = Path.Combine(portable ? root : AppContext.BaseDirectory, ".update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string msi = Path.Combine(stage, "DeskKit.msi");
            if (portable)
            {
                ReleasePackage.Extract(bytes, stage);
                if (Product(Path.Combine(stage, "DeskKit.exe")) != update.Tag) throw new InvalidDataException();
            }
            else File.WriteAllBytes(msi, bytes);

            if (host.HasExited || !OwnsTray() || Product(app) != current) return 0;
            heading = "更新已取消";
            error = "DeskKit 未能退出，请关闭正在使用的窗口后重试。";
            // WM_COMMAND, tray ExitCommand. Never terminate the host or the guard.
            if (!PostMessageW(tray, 0x111, 2, 0) || !host.WaitForExit(30000)) throw new IOException();
            heading = "升级失败";
            error = "请从 GitHub 发布页重新下载。";
            try
            {
                WaitForGuard(root);
                if (portable)
                {
                    preserve = true;
                    ReleasePackage.ReplacePortable(root, stage);
                    preserve = false;
                }
                else
                {
                    using var installer = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"))
                    {
                        ArgumentList = { "/i", msi, "/passive", "/norestart" }
                    })!;
                    installer.WaitForExit();
                    if (installer.ExitCode != 0) throw new IOException();
                }
                if (Product(app) != update.Tag) throw new IOException();
            }
            finally
            {
                if (!preserve || Product(app) == current)
                    Process.Start(new ProcessStartInfo(app) { WorkingDirectory = root })?.Dispose();
            }
            return 0;
        }
        catch (Exception exception)
        {
            if (interactive) WindowIcon.Prompt(0, "DeskKit 更新", heading, error, warning: true, details: exception.Message);
            return 2;
        }
        finally
        {
            if (stage != null && !preserve)
            {
                try { Directory.Delete(stage, true); }
                catch (Exception) { /* A scanner may still hold the package. */ }
            }
        }
    }

    private static void WaitForGuard(string root)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                using var guard = File.Open(Path.Combine(root, "DeskKit.Guard.exe"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (IOException) when (attempt < 50) { Thread.Sleep(100); }
        }
    }

}
