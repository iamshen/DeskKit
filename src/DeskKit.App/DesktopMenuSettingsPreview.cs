using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.App;

internal static partial class DesktopMenuSettingsPreview
{
    public static int Run(string dataDirectory, string hivePath)
    {
        dataDirectory = Path.GetFullPath(dataDirectory);
        int result = RegLoadAppKeyW(Path.GetFullPath(hivePath), out var handle, 0x2001F, 1, 0);
        if (result != 0)
            throw new Win32Exception(result);

        using (handle)
        using (var classes = RegistryKey.FromHandle(handle))
        using (var mailbox = new DesktopMenuMailbox())
        using (var tray = new TrayIcon(0, restart: null))
        {
            tray.AttachDesktopMenu(mailbox, classes);
            tray.OpenSettings = owner => SettingsCenter.Show(owner, dataDirectory, _ => { }, tray);
            return DesktopFenceWindow.RunPreviewLoop();
        }
    }

    [LibraryImport("advapi32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegLoadAppKeyW(string file, out SafeRegistryHandle result, uint access, uint options, uint reserved);
}
