using System.ComponentModel;
using System.Diagnostics;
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

    // Keep the native mutex owned by the entry thread for the lifetime of the host.
    pipe.RunAsync(
        () => Trace.TraceInformation("桌匣收到重复启动的唤醒请求。"),
        CancellationToken.None).GetAwaiter().GetResult();
    return 0;
}
catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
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
