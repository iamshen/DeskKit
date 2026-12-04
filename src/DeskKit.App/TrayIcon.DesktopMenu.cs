using Microsoft.Win32;
using System.Security;
using DeskKit.Shell.ContextMenu;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const uint DesktopMenuWake = 0x8062;
    private const uint DesktopMenuCommand = 8;
    private DesktopMenuMailbox? desktopMenu;
    private bool desktopMenuRunning;

    public void AttachDesktopMenu(DesktopMenuMailbox mailbox)
    {
        RefreshDesktopMenu();
        desktopMenu = mailbox;
        mailbox.Attach(() => PostMessageW(window, DesktopMenuWake, 0, 0));
    }

    private void RunDesktopMenuActions()
    {
        if (desktopMenuRunning)
            return;
        desktopMenuRunning = true;
        try
        {
            while (desktopMenu is not null && desktopMenu.TryTake(out var action))
            {
                Command(action switch
                {
                    DesktopMenuAction.Organize => OrganizeCommand,
                    DesktopMenuAction.NewFence => NewFenceCommand,
                    DesktopMenuAction.MapFolder => MapFolderCommand,
                    DesktopMenuAction.NewNote => NoteCommand,
                    DesktopMenuAction.ToggleVisibility => ToggleFencesCommand,
                    DesktopMenuAction.OpenSearch => SearchCommand,
                    DesktopMenuAction.OpenSettings => SettingsCommand,
                    DesktopMenuAction.Exit => ExitCommand,
                    _ => 0u
                });
                if (action == DesktopMenuAction.Exit)
                {
                    desktopMenu?.Dispose();
                    return;
                }
            }
        }
        finally { desktopMenuRunning = false; }
    }

    private static void RefreshDesktopMenu()
    {
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(DesktopMenuRegistration.CurrentUserClasses, writable: true);
            string? executable = Environment.ProcessPath;
            if (classes is not null && executable is not null &&
                DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs))
                DesktopMenuRegistration.NotifyShell();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
        {
            // A stale or locked registration does not prevent opening the desktop host.
        }
    }

    private static uint DesktopMenuState()
    {
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(DesktopMenuRegistration.CurrentUserClasses);
            return classes is not null && DesktopMenuRegistration.IsEnabled(classes) ? 8u : 0u; // MF_CHECKED
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return 1; // MF_GRAYED
        }
    }

    private void ToggleDesktopMenu()
    {
        try
        {
            using var classes = Registry.CurrentUser.CreateSubKey(DesktopMenuRegistration.CurrentUserClasses);
            if (DesktopMenuRegistration.IsEnabled(classes))
                DesktopMenuRegistration.Disable(classes);
            else
                DesktopMenuRegistration.Enable(classes, Environment.ProcessPath ?? string.Empty, DesktopMenuActions.Verbs);
            DesktopMenuRegistration.NotifyShell();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException or ArgumentException)
        {
            StartupDialog.ShowDesktopMenuError(window, exception.Message);
        }
    }
}
