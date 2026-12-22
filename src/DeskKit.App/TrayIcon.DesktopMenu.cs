using Microsoft.Win32;
using System.Security;
using DeskKit.Shell.ContextMenu;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const uint DesktopMenuWake = 0x8062;
    private const uint DesktopMenuCommand = 8;
    private DesktopMenuMailbox? desktopMenu;
    private RegistryKey? desktopMenuClasses;
    private bool desktopMenuRunning;

    public Action<nint>? OpenRecent { private get; set; }

    public bool HasDesktopMenu => desktopMenu is not null;

    public void AttachDesktopMenu(DesktopMenuMailbox mailbox, RegistryKey? isolatedClasses = null)
    {
        desktopMenuClasses = isolatedClasses;
        if (isolatedClasses is null)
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
                if (action == DesktopMenuAction.OpenRecent)
                {
                    OpenRecent?.Invoke(window);
                    continue;
                }
                Command(action switch
                {
                    DesktopMenuAction.Organize => OrganizeCommand,
                    DesktopMenuAction.NewFence => NewFenceCommand,
                    DesktopMenuAction.MapFolder => MapFolderCommand,
                    DesktopMenuAction.NewNote => NoteCommand,
                    DesktopMenuAction.ToggleVisibility => ToggleFencesCommand,
                    DesktopMenuAction.OpenSearch => SearchCommand,
                    DesktopMenuAction.OpenCalendar => CalendarCommand,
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

    public bool DesktopMenuEnabled()
    {
        if (desktopMenuClasses is not null)
            return DesktopMenuRegistration.IsEnabled(desktopMenuClasses);

        using var classes = Registry.CurrentUser.OpenSubKey(DesktopMenuRegistration.CurrentUserClasses);
        return classes is not null && DesktopMenuRegistration.IsEnabled(classes);
    }

    public void SetDesktopMenuEnabled(bool enabled)
    {
        if (desktopMenuClasses is not null)
        {
            SetRegistration(desktopMenuClasses, enabled);
            return;
        }

        using var classes = enabled ? Registry.CurrentUser.CreateSubKey(DesktopMenuRegistration.CurrentUserClasses) :
            Registry.CurrentUser.OpenSubKey(DesktopMenuRegistration.CurrentUserClasses, writable: true);
        if (classes is null)
            return;
        string executable = Environment.ProcessPath ?? string.Empty;
        if (enabled)
        {
            SetRegistration(classes, true);
            DesktopMenuIdentity.ApplyVisibility(classes, executable);
        }
        else if (DesktopMenuIdentity.OwnsInstalledIdentity(executable))
            DesktopMenuRegistration.HideModern(classes);
        else
            SetRegistration(classes, false);
        DesktopMenuRegistration.NotifyShell();
    }

    private static void SetRegistration(RegistryKey classes, bool enabled)
    {
        if (enabled)
            DesktopMenuRegistration.Enable(classes, Environment.ProcessPath ?? string.Empty, DesktopMenuActions.Verbs);
        else
            DesktopMenuRegistration.Disable(classes);
    }

    private uint DesktopMenuState()
    {
        try
        {
            return DesktopMenuEnabled() ? 8u : 0u; // MF_CHECKED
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
            SetDesktopMenuEnabled(!DesktopMenuEnabled());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException or ArgumentException)
        {
            StartupDialog.ShowDesktopMenuError(window, exception.Message);
        }
    }
}
