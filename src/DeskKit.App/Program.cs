using System.Runtime.InteropServices;
using DeskKit.Core.Storage;

try
{
    PathResolver.Initialize();
    return 0;
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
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
