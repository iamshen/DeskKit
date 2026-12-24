using System.ComponentModel;
using System.Diagnostics;
using DeskKit.Host.Desktop;
using System.Runtime.InteropServices;
using DeskKit.Core.Storage;
using DeskKit.Core.Layouts;
using DeskKit.Core.Settings;
using DeskKit.Shell.ContextMenu;
using DeskKit.Widgets;

namespace DeskKit.App;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (IconRecovery.TryRunWatchdog(args, out var watchdogExitCode))
            return watchdogExitCode;

        if (args is [NotePictureWorker.Switch, var picturePath, var pictureWidth, var pictureHeight])
            return NotePictureWorker.Run(picturePath, pictureWidth, pictureHeight);

        if (args is [RecentShellCommand.Switch])
            return RecentShellCommand.RunWorker();

        if (args is ["--install-desktop-menu"] or ["--upgrade-desktop-menu"])
            return InstallDesktopMenu(args[0] == "--install-desktop-menu");

        return DesktopUiThread.Run(() => Run(args));
    }

    private static int InstallDesktopMenu(bool newInstallation)
    {
        try
        {
            using var classes = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(DesktopMenuRegistration.CurrentUserClasses);
            string executable = Environment.ProcessPath ?? string.Empty;
            if (newInstallation)
                DesktopMenuRegistration.EnableNewInstallation(classes, executable, DesktopMenuActions.Verbs);
            bool enabled = DesktopMenuRegistration.EnabledFor(classes, executable, DesktopMenuActions.Verbs);
            if (enabled)
                DesktopMenuRegistration.RefreshEnabled(classes, executable, DesktopMenuActions.Verbs);
            DesktopMenuIdentity.ApplyInstalledPayload(classes, executable, enabled);
            DesktopMenuRegistration.NotifyShell();
            return 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == FenceIconCommand.Switch)
                return FenceIconCommand.RunWorker();
            if (args.Length != 0 && args[0] == "--preview-folder")
                return FencePreview.Run(args);
            if (args is ["--preview-widget-sync", var syncDirectory])
            {
                string directory = Path.GetFullPath(syncDirectory);
                ApplyWidgetImport(directory);
                SettingsCenter.Show(0, directory, _ => { });
                return 0;
            }
            if (args is ["--preview-widget-sync-watch", var watchedDirectory])
            {
                string directory = Path.GetFullPath(watchedDirectory);
                ApplyWidgetImport(directory);
                using var monitor = new WidgetSyncMonitor(directory);
                ConfigureWidgetMonitor(monitor, directory);
                using var tray = new TrayIcon(0, restart: null)
                {
                    OpenSettings = owner => SettingsCenter.Show(owner, directory, _ => { }, configureSync: monitor.Configure)
                };
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args is ["--preview-widget-sync-live", var liveDirectory])
            {
                string directory = Path.GetFullPath(liveDirectory);
                ApplyWidgetImport(directory);
                using var todos = new TodoPanelSession(directory);
                using var calendar = new CalendarPanel(directory);
                using var notes = new NoteSession(directory);
                using var search = new QuickSearchSession(directory, directory, todos, notes, preview: true);
                calendar.NewNote = notes.Create;
                calendar.Search = search.Show;
                using var tray = new TrayIcon(0, restart: null)
                {
                    OpenTodos = todos.Show,
                    OpenCalendar = calendar.Show,
                    ThemeChanged = () => { calendar.ThemeChanged(); todos.ThemeChanged(); },
                    OpenNoteBin = notes.ShowBin,
                    NewNote = notes.Create
                };
                using var live = new WidgetLiveSync(directory, tray, notes, todos, calendar, search);
                tray.OpenSettings = owner => SettingsCenter.Show(owner, directory, _ => { }, tray, configureSync: live.Configure);
                tray.ConfigureSearch(search.Show, shortcutName: null);
                notes.Restore(tray.Handle);
                live.Start();
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args is ["--preview-todo-reminders", var todoReminderDirectory])
            {
                string directory = Path.GetFullPath(todoReminderDirectory);
                using var tray = new TrayIcon(0, restart: null);
                tray.OpenSettings = owner => SettingsCenter.Show(owner, directory, _ => { }, tray);
                tray.EnableTodoReminders(directory, count => Console.WriteLine($"todo-reminders delivered={count}"));
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args is ["--preview-calendar", var calendarDirectory])
            {
                using var calendar = new CalendarPanel(Path.GetFullPath(calendarDirectory));
                using var tray = new TrayIcon(0, restart: null) { OpenCalendar = calendar.Show, ThemeChanged = calendar.ThemeChanged };
                tray.OpenSettings = owner => SettingsCenter.Show(owner, calendarDirectory, calendar.ApplyDisplay, tray);
                tray.EnableCalendarReminders(calendarDirectory);
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args is ["--preview-calendar-desktop", var calendarDesktopDirectory])
            {
                using var calendar = new CalendarPanel(Path.GetFullPath(calendarDesktopDirectory), desktopAppearance: true);
                using var tray = new TrayIcon(0, restart: null) { OpenCalendar = calendar.Show, ThemeChanged = calendar.ThemeChanged };
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args.Length != 0 && args[0] == "--preview-notes")
            {
                if (args.Length is not (2 or 3))
                    return 2;
                string directory = Path.GetFullPath(args[1]);
                using var tray = new TrayIcon(0, restart: null);
                using var notes = new NoteSession(directory, args.Length == 3
                    ? () => NoteClipboard.ReadFixture(args[2]) : null);
                tray.NewNote = notes.Create;
                tray.OpenNoteBin = notes.ShowBin;
                tray.OpenSettings = owner => SettingsCenter.Show(owner, directory, _ => { });
                notes.Restore(tray.Handle);
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args.Length != 0 && args[0] == "--preview-todos")
            {
                if (args.Length != 2)
                    return 2;
                string directory = Path.GetFullPath(args[1]);
                using var todos = new TodoPanelSession(directory);
                using var tray = new TrayIcon(0, restart: null) { OpenTodos = todos.Show, ThemeChanged = todos.ThemeChanged };
                tray.OpenSettings = owner => SettingsCenter.Show(owner, directory, _ => { }, applyTodoDisplay: todos.ApplyDisplay);
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args.Length != 0 && args[0] == "--preview-fences")
            {
                if (args.Length is not (2 or 3))
                    return 2;
                string? option = args.Length == 3 ? args[2] : null;
                bool traceFrames = option == "--trace-frames";
                if (option?.StartsWith("--wallpaper=", StringComparison.Ordinal) == true)
                    return FenceMappingPreview.Run(args[1], null, traceFrames: false, Path.GetFullPath(option["--wallpaper=".Length..]));
                return FenceMappingPreview.Run(args[1], traceFrames ? null : option, traceFrames);
            }
            if (args.Length is 2 or 3 && args[0] == "--preview-quick-search")
            {
                string previewData = Path.GetFullPath(args[1]);
                using var todos = new TodoPanelSession(previewData);
                using var notes = new NoteSession(previewData);
                using var search = new QuickSearchSession(previewData, Path.Combine(previewData, "cache"), todos, notes,
                    preview: true, everythingInstance: args.Length == 3 ? args[2] : null);
                using var tray = new TrayIcon(0, restart: null);
                tray.ConfigureSearch(search.Show, LayoutStore.Load(previewData).SearchHotkey);
                tray.OpenSettings = owner => SettingsCenter.Show(owner, previewData, _ => { }, tray, search: search,
                    previewSearch: true, applyTodoDisplay: todos.ApplyDisplay);
                return Host.Rendering.DesktopFenceWindow.RunPreviewLoop();
            }
            if (args.Length != 0 && args[0] == "--preview-desktop-menu-settings")
                return args.Length == 3 ? DesktopMenuSettingsPreview.Run(args[1], args[2]) : 2;

            bool measureMountedHost = args.Length != 0 && args[0] == "--measure-mounted-host";
            if (measureMountedHost && (args.Length != 1 || !File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag"))))
                return 2;
            DesktopMenuAction? startupAction = null;
            if (args.Length != 0 && args[0] == DesktopMenuRegistration.ActionSwitch)
            {
                if (args.Length != 2 || !DesktopMenuActions.TryParse(args[1], out var action))
                    return 2;
                startupAction = action;
            }

            using var instance = SingleInstance.TryAcquire();
            var pipe = new HostPipe();
            if (instance is null)
            {
                if (measureMountedHost) return 2;
                var request = startupAction is { } action ? pipe.TryDesktopActionAsync(action) : pipe.TryActivateAsync();
                if (request.GetAwaiter().GetResult())
                    return 0;

                Console.Error.WriteLine("DeskKit 已有实例，当前会话无法发送请求。");
                return 2;
            }
            if (startupAction == DesktopMenuAction.Exit)
                return 0;

            var paths = PathResolver.Initialize();
            if (!measureMountedHost) IconRecovery.RepairPending(paths.CacheDirectory);
            ApplyWidgetImport(paths.DataDirectory);

            while (true)
            {
                string[] conflicts = DesktopConflictSettings.IsEnabled(paths.DataDirectory) ? ConflictDetector.Detect() : [];
                if (conflicts.Length != 0)
                {
                    StartupDialog.ShowConflicts(conflicts);
                    return 10;
                }

                bool restart = false;
                using var stopping = new CancellationTokenSource();
                using var menu = new DesktopMenuMailbox();
                Task? listener = null;
                try
                {
                    int result = DesktopManager.Run(hwnd =>
                    {
                        if (startupAction is { } action)
                            menu.Post(action);
                        listener = pipe.RunAsync(() => DesktopManager.Activate(hwnd), DesktopManager.GetStatus, menu.Post, stopping.Token);
                        if (listener.IsFaulted)
                            listener.GetAwaiter().GetResult();
                        var desktop = new MountedDesktop(hwnd, () => restart = true, paths, menu, measureMountedHost);
                        if (measureMountedHost) Console.WriteLine($"mounted tick={Stopwatch.GetTimestamp()}");
                        startupAction = null;
                        return desktop;
                    });
                    if (result == DesktopManager.RemountAfterShellRestart)
                        continue;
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
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException or COMException)
        {
            StartupDialog.ShowError(exception.Message);
            return 1;
        }
    }

    private static void ApplyWidgetImport(string directory)
    {
        var sync = new WidgetSync(directory);
        if (!sync.HasPending)
            return;
        try { sync.ApplyPending(WidgetSyncFolder.Read(directory)); }
        catch (Exception error) when (SettingsCenter.IsSettingsError(error))
        {
            StartupDialog.ShowWidgetSyncError(error.Message);
        }
    }

    internal static void ConfigureWidgetMonitor(WidgetSyncMonitor monitor, string directory)
    {
        try { monitor.Configure(WidgetSyncFolder.Read(directory)); }
        catch (Exception error) when (SettingsCenter.IsSettingsError(error))
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
    }
}

internal sealed class MountedDesktop : IDisposable
{
#if DESKKIT_RELEASE
    private static bool IsPackageManaged(bool portable)
    {
        if (portable)
            return File.Exists(Path.Combine(AppContext.BaseDirectory, "scoop.flag"));

        using var installer = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\DeskKit\Installer");
        return installer?.GetValue("Manager") is "winget" or "chocolatey";
    }
#endif

    private readonly TrayIcon tray;
    private IconRecovery? recovery;
    private readonly FenceSession fences;
    private readonly TodoPanelSession todos;
    private readonly CalendarPanel calendar;
    private readonly NoteSession notes;
    private readonly QuickSearchSession search;
    private readonly WidgetLiveSync widgetSync;

    public MountedDesktop(nint hwnd, Action restart, StoragePaths paths, DesktopMenuMailbox menu, bool measure = false)
    {
        string dataDirectory = paths.DataDirectory;
        string cacheDirectory = paths.CacheDirectory;
        fences = new FenceSession(hwnd, dataDirectory, measure ? [] : null, traceFrames: measure);
        todos = new TodoPanelSession(dataDirectory, desktopHosted: true);
        calendar = new CalendarPanel(dataDirectory, desktopHosted: true);
        notes = new NoteSession(dataDirectory, desktopHosted: true);
        search = new QuickSearchSession(dataDirectory, cacheDirectory, todos, notes);
        fences.WidgetWindows = () => [calendar.WidgetWindow, todos.WidgetWindow, .. notes.WidgetWindows];
        calendar.OccupiedWindows = () => [todos.WidgetWindow, .. notes.WidgetWindows, .. fences.FenceWindows];
        calendar.OrganizeDesktop = fences.Organize;
        calendar.NewNote = notes.Create;
        calendar.Search = search.Show;
        try
        {
            tray = new TrayIcon(hwnd, restart, fences.NewFence, fences.MapFolder);
#if DESKKIT_RELEASE
            if (!IsPackageManaged(paths.IsPortable))
                tray.EnableUpdates(cacheDirectory);
#endif
            widgetSync = new WidgetLiveSync(dataDirectory, tray, notes, todos, calendar, search);
            try
            {
                tray.Organize = fences.Organize;
                tray.UndoOrganization = fences.UndoOrganization;
                tray.CanUndoOrganization = fences.CanUndoOrganization;
                tray.ToggleFences = () => ToggleDesktopVisibility(false);
                tray.OpenTodos = todos.Show;
                tray.OpenCalendar = calendar.Show;
                tray.OpenSettings = owner => SettingsCenter.Show(owner, dataDirectory, calendar.ApplyDisplay, tray, widgetSync.Configure,
                    search, applyTodoDisplay: todos.ApplyDisplay, applyRules: fences.ApplyRules,
                    applyAppearance: fences.ApplyAppearance, layoutRestored: tray.RestartDesktop, portableMode: paths.IsPortable,
                    applyDesktopDoubleClick: measure ? null : ApplyDesktopDoubleClick);
                tray.EnableCalendarReminders(dataDirectory);
                tray.EnableTodoReminders(dataDirectory);
                tray.ConfigureSearch(search.Show, fences.SearchHotkey);
                tray.OpenRecent = search.ShowRecent;
                tray.NewNote = notes.Create;
                tray.ConfigureActionHotkeys(dataDirectory);
                tray.TimeChanged = calendar.ClockChanged;
                tray.ThemeChanged = () => { calendar.ThemeChanged(); todos.ThemeChanged(); };
                tray.DisplayChanged = () =>
                {
                    notes.RefreshPinnedMonitors();
                    todos.RefreshPosition();
                    calendar.RefreshPosition();
                };
                tray.OpenNoteBin = notes.ShowBin;
                if (!measure) tray.AttachDesktopMenu(menu);
                doubleClickEnabled = fences.DoubleClickEnabled;
                doubleClickWidgets = fences.DoubleClickHideWidgets;
                void UpdateIconOwnership()
                {
                    if (fences.HasWindows == (recovery is not null)) return;
                    if (!measure) ApplyDesktopDoubleClick(doubleClickEnabled, doubleClickWidgets);
                    if (fences.HasWindows)
                        recovery = measure ? IconRecovery.MeasureWatchdog(cacheDirectory) : IconRecovery.TakeOver(cacheDirectory);
                    else
                    {
                        recovery?.Dispose();
                        recovery = null;
                    }
                    DesktopManager.RefreshDesktopInput();
                }
                fences.WindowsChanged += UpdateIconOwnership;
                UpdateIconOwnership();
                notes.Restore(tray.Handle);
                widgetSync.Start();
            }
            catch
            {
                try { widgetSync.Dispose(); notes.Dispose(); }
                finally
                {
                    try { tray.Dispose(); }
                    finally { recovery?.Dispose(); }
                }
                throw;
            }
        }
        catch
        {
            fences.Dispose();
            throw;
        }
    }

    private bool doubleClickEnabled, doubleClickWidgets;

    private void ApplyDesktopDoubleClick(bool enabled, bool widgets)
    {
        tray.SetDesktopClicks(fences.HasWindows ? fences.ClearSelection : null,
            enabled && fences.HasWindows ? () => ToggleDesktopVisibility(doubleClickWidgets) : null);
        doubleClickEnabled = enabled;
        doubleClickWidgets = widgets;
        if (!enabled || !widgets || !fences.HasWindows)
            SetWidgetsVisible(true);
    }

    private void ToggleDesktopVisibility(bool includeWidgets)
    {
        fences.ToggleVisibility();
        if (fences.IsVisible || includeWidgets)
            SetWidgetsVisible(fences.IsVisible);
    }

    private void SetWidgetsVisible(bool show)
    {
        notes.SetDesktopVisible(show);
        todos.SetDesktopVisible(show);
        calendar.SetDesktopVisible(show);
    }

    public void Dispose()
    {
        widgetSync.Dispose();
        try
        {
            fences.Dispose();
        }
        finally
        {
            try { search.Dispose(); notes.Dispose(); }
            finally
            {
                try { calendar.Dispose(); todos.Dispose(); }
                finally
                {
                    try { tray.Dispose(); }
                    finally { recovery?.Dispose(); }
                }
            }
        }
    }
}

internal static partial class StartupDialog
{
    public static void ShowError(string message) => WindowIcon.Message(0, message, "DeskKit 无法启动", 0x10);
    public static void ShowDesktopMenuError(nint owner, string message) => WindowIcon.Message(owner, message, "桌面右键菜单", 0x10);
    public static void ShowWidgetSyncError(string message) => WindowIcon.Message(0, message, "轻办公同步", 0x30);
    public static void ShowSearchError(nint owner, string message) => WindowIcon.Message(owner, message, "快捷搜索", 0x10);

    public static void ShowConflicts(string[] products)
    {
        string message = $"{string.Join(Environment.NewLine, products)}{Environment.NewLine}{Environment.NewLine}退出以上工具后，重新打开 DeskKit。";
        WindowIcon.Prompt(0, "DeskKit · 桌面工具冲突", "请先关闭冲突工具", message, warning: true);
    }

}
