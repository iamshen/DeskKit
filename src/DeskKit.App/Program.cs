using System.ComponentModel;
using DeskKit.Host.Desktop;
using System.Runtime.InteropServices;
using DeskKit.App;
using DeskKit.Core.Storage;

try
{
    using var instance = SingleInstance.TryAcquire();
    var pipe = new HostPipe();
    if (instance is null)
    {
        if (pipe.TryActivateAsync().GetAwaiter().GetResult())
            return 0;

        Console.Error.WriteLine("桌匣已有实例，当前会话无法唤醒。");
        return 2;
    }

    PathResolver.Initialize();

    while (true)
    {
        bool restart = false;
        using var stopping = new CancellationTokenSource();
        Task? listener = null;
        try
        {
            int result = DesktopManager.Run(hwnd =>
            {
                listener = pipe.RunAsync(() => DesktopManager.Activate(hwnd), DesktopManager.GetStatus, stopping.Token);
                if (listener.IsFaulted)
                    listener.GetAwaiter().GetResult();
                return new TrayIcon(hwnd, () => restart = true);
            });
            if (result != 0 || !restart)
                return result;
        }
        finally
        {
            stopping.Cancel();
            listener?.GetAwaiter().GetResult();
        }
    }
}
catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
{
    StartupDialog.ShowError(exception.Message);
    return 1;
}

internal static partial class StartupDialog
{
    public static void ShowError(string message) => MessageBox(0, message, "DeskKit 无法启动", 0x10);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string message, string caption, uint type);
}
