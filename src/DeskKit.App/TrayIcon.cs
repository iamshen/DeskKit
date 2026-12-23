using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon : IDisposable
{
    private const string Name = "DeskKit.Tray";
    private const uint Callback = 0x8001;
    private const uint WidgetSyncWake = 0x8065;
    private const nuint WidgetSyncRetryTimer = 0xCE02;
    private const uint RestartCommand = 1, ExitCommand = 2, NewFenceCommand = 3, MapFolderCommand = 4, ToggleFencesCommand = 5, OrganizeCommand = 6;
    private const uint SettingsCommand = 12, UndoOrganizationCommand = 60;
    public Action<nint>? OpenSettings { private get; set; }
    private const uint MenuSeparator = 0x0800, MenuGrayed = 1;
    private const uint TodoCommand = 7, NoteCommand = 9, CalendarCommand = 10;
    private static TrayIcon? current;
    private const nuint ReclaimTimer = 0xCE11;
    private bool reclaimPending;

    internal static void CancelIdleReclaim()
    {
        if (current is { window: not 0 } tray)
        {
            tray.reclaimPending = false;
            KillTimer(tray.window, ReclaimTimer);
        }
    }

    internal static void ScheduleIdleReclaim()
    {
        // Reuse the timer so a burst of layout changes gets a single collection.
        if (current is { window: not 0 } tray)
            tray.reclaimPending = SetTimer(tray.window, ReclaimTimer, 2300, 0) != 0;
    }

    private readonly nint module = GetModuleHandleW(null);
    private readonly nint host;
    private readonly Action? restart;
    private readonly Action<nint>? newFence;
    private readonly Action<nint>? mapFolder;
    private readonly uint taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private nint window;
    private IconData icon;
    public Action<nint>? UndoOrganization { private get; set; }
    public Func<bool>? CanUndoOrganization { private get; set; }
    public Action<nint>? Organize { private get; set; }
    public Action? ToggleFences { private get; set; }
    public Action<nint>? OpenCalendar { private get; set; }
    public Action<nint>? OpenTodos { private get; set; }
    public Action<nint>? OpenNoteBin { private get; set; }
    public Action? TimeChanged { private get; set; }
    public Action? DisplayChanged { private get; set; }
    public Action? ThemeChanged { private get; set; }
    public Action<nint>? NewNote { private get; set; }
    public nint Handle => window;
    public bool HasDesktopHost => host != 0;
    private DesktopClickInput? desktopClicks;
    public Action<bool>? ApplyWidgetSync { private get; set; }
    public bool HasLiveWidgetSync => ApplyWidgetSync is not null;
    public void WakeWidgetSync() => PostMessageW(window, WidgetSyncWake, 0, 0);
    public void RetryWidgetSync() => SetTimer(window, WidgetSyncRetryTimer, 750, 0);
    public void ReportWidgetSync(string message) => NotifyReminder("轻办公同步", message);

    public void SetDesktopClicks(Action? clearSelection, Action? toggle)
    {
        desktopClicks?.Dispose();
        desktopClicks = clearSelection is null ? null : new DesktopClickInput(window, clearSelection, toggle);
    }

    public TrayIcon(nint host, Action? restart, Action<nint>? newFence = null, Action<nint>? mapFolder = null)
    {
        this.host = host;
        this.restart = restart;
        this.newFence = newFence;
        this.mapFolder = mapFolder;
        fixed (char* name = Name)
        {
            WindowClass wc = new() { Size = (uint)sizeof(WindowClass), Module = module, Icon = WindowIcon.Large, SmallIcon = WindowIcon.Small, Procedure = &Proc, Name = name };
            if (RegisterClassExW(ref wc) == 0)
                throw new Win32Exception();
        }
        current = this;
        try
        {
            window = CreateWindowExW(0x80, Name, "DeskKit", 0x80000000, 0, 0, 0, 0, 0, 0, module, 0);
            if (window == 0 || taskbarCreated == 0)
                throw new Win32Exception();
            icon.Size = (uint)sizeof(IconData);
            icon.Window = window;
            icon.Id = 1;
            icon.Flags = 1 | 2 | 4; // NIF_MESSAGE, NIF_ICON, NIF_TIP
            icon.Message = Callback;
            icon.Icon = WindowIcon.Large;
            fixed (char* tip = icon.Tip)
                "DeskKit".AsSpan().CopyTo(new Span<char>(tip, 128));
            if (icon.Icon == 0 || !NotifyShell(0, ref icon))
                throw new InvalidOperationException("无法注册 DeskKit 托盘图标。");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Volatile.Write(ref remindersStopped, true);
        UnregisterSearchHotKey();
        noteHotkey.Unregister(window);
        visibilityHotkey.Unregister(window);
        desktopMenu?.Dispose();
        desktopMenu = null;
        desktopClicks?.Dispose();
        desktopClicks = null;
        if (window != 0)
        {
            NotifyShell(2, ref icon);
            DestroyWindow(window);
            window = 0;
        }
        current = null;
        UnregisterClassW(Name, module);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Proc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        var self = current;
        if (self != null && hwnd == self.window)
        {
            if (message == 0x113 && wParam == UpdateTimer)
            {
                SetTimer(hwnd, UpdateTimer, 86_400_000, 0);
                self.CheckUpdates(false);
                return 0;
            }
            if (message == PresentReminder)
                return self.PresentPendingReminder() ? 1 : 0;
            if (message == 0x113 && wParam == ReclaimTimer)
            {
                KillTimer(hwnd, ReclaimTimer);
                if (self.reclaimPending)
                {
                    self.reclaimPending = false;
                    IdleMemory.ReleaseTransientResources();
                }
                return 0;
            }
            if (message == 0x113 && wParam == WidgetReminderTimer)
            {
                self.CheckWidgetReminders();
                return 0;
            }
            if (message == WidgetSyncWake || message == 0x113 && wParam == WidgetSyncRetryTimer)
            {
                KillTimer(hwnd, WidgetSyncRetryTimer);
                self.ApplyWidgetSync?.Invoke(message == WidgetSyncWake);
                return 0;
            }
            if (message == 0x0312 && self.DispatchHotkey(wParam))
                return 0;
            if (message == DesktopMenuWake)
            {
                self.RunDesktopMenuActions();
                return 0;
            }
            if (message == 0x001E) self.TimeChanged?.Invoke(); // WM_TIMECHANGE
            if (self.ThemeChanged is { } themeChanged && (message == 0x031A ||
                message == 0x001A && lParam != 0 && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet"))
                themeChanged();
            if (message == 0x007E || message == 0x0219 && wParam == 7 || message == 0x001A && wParam == 47)
                self.DisplayChanged?.Invoke(); // WM_DISPLAYCHANGE, DBT_DEVNODES_CHANGED or SPI_SETWORKAREA.
            if (message == 0x00FF) // WM_INPUT; DefWindowProc releases the input packet.
                self.desktopClicks?.Input(lParam);
            if (message == self.taskbarCreated)
                NotifyShell(0, ref self.icon);
            if (message == Callback && (uint)lParam is 0x205 or 0x7B or 0x203)
                self.ShowMenu();
            if (message == 0x111)
                self.Command((uint)wParam & 0xffff);
        }
        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private void ShowMenu()
    {
        nint menu = CreatePopupMenu();
        if (menu == 0)
            return;
        try
        {
            bool hasDesktopCommands = Organize is not null || UndoOrganization is not null ||
                newFence is not null || mapFolder is not null || ToggleFences is not null;
            bool hasWidgetCommands = OpenCalendar is not null || OpenTodos is not null ||
                NewNote is not null || OpenNoteBin is not null || openSearch is not null;
            bool hasSettingsCommands = OpenSettings is not null || desktopMenu is not null;

            if (Organize is not null)
                AppendMenuW(menu, 0, OrganizeCommand, "一键整理桌面");
            if (UndoOrganization is not null)
                AppendMenuW(menu, CanUndoOrganization?.Invoke() == true ? 0 : MenuGrayed, UndoOrganizationCommand, "撤销上次整理");
            if (newFence is not null)
                AppendMenuW(menu, 0, NewFenceCommand, "新建格子");
            if (mapFolder is not null)
                AppendMenuW(menu, 0, MapFolderCommand, DesktopMenuActions.MapFolderLabel);
            if (ToggleFences is not null)
                AppendMenuW(menu, 0, ToggleFencesCommand, visibilityHotkey.Registered ? DesktopMenuActions.ToggleVisibilityLabel + "\t" + VisibilityShortcut : DesktopMenuActions.ToggleVisibilityLabel);
            if (hasDesktopCommands && hasWidgetCommands)
                AppendMenuW(menu, MenuSeparator, 0, null);

            if (OpenCalendar is not null)
                AppendMenuW(menu, 0, CalendarCommand, "月历");
            if (OpenTodos is not null)
                AppendMenuW(menu, 0, TodoCommand, "待办");
            if (NewNote is not null)
                AppendMenuW(menu, 0, NoteCommand, noteHotkey.Registered ? "新建桌面便签\t" + NewNoteShortcut : "新建桌面便签");
            if (OpenNoteBin is not null)
                AppendMenuW(menu, 0, 13, "便签回收站");
            if (openSearch is not null)
                AppendMenuW(menu, 0, SearchCommand, searchHotKeyRegistered ? "快捷搜索\t" + SearchShortcut : "快捷搜索");
            if ((hasDesktopCommands || hasWidgetCommands) && hasSettingsCommands)
                AppendMenuW(menu, MenuSeparator, 0, null);

            if (OpenSettings is not null)
                AppendMenuW(menu, 0, SettingsCommand, "设置中心");
            if (desktopMenu is not null)
                AppendMenuW(menu, DesktopMenuState(), DesktopMenuCommand, "桌面右键菜单");
            if (hasDesktopCommands || hasWidgetCommands || hasSettingsCommands)
                AppendMenuW(menu, MenuSeparator, 0, null);

            if (restart is not null)
                AppendMenuW(menu, 0, RestartCommand, "重启桌面图标");
            if (updateCache != null)
                AppendMenuW(menu, 0, UpdateCommand, "检查更新");
            AppendMenuW(menu, 0, ExitCommand, DesktopMenuActions.ExitLabel);
            GetCursorPos(out Point point);
            SetForegroundWindow(window);
            uint command;
            using (new NativeControls.MenuSurface(window, menu, point.X, point.Y))
                command = TrackPopupMenu(menu, 0x102, point.X, point.Y, 0, window, 0);
            PostMessageW(window, 0, 0, 0);
            Command(command);
        }
        finally { DestroyMenu(menu); }
    }

    private void Command(uint command)
    {
        switch (command)
        {
            case UpdateCommand:
                CheckUpdates(true);
                break;
            case SettingsCommand:
                OpenSettings?.Invoke(window);
                break;
            case CalendarCommand:
                OpenCalendar?.Invoke(window);
                break;
            case 13:
                OpenNoteBin?.Invoke(window);
                break;
            case NoteCommand:
                NewNote?.Invoke(window);
                break;
            case SearchCommand:
                openSearch?.Invoke(window);
                break;
            case TodoCommand:
                OpenTodos?.Invoke(window);
                break;
            case DesktopMenuCommand when desktopMenu is not null:
                ToggleDesktopMenu();
                break;
            case UndoOrganizationCommand:
                UndoOrganization?.Invoke(window);
                break;
            case OrganizeCommand:
                Organize?.Invoke(window);
                break;
            case ToggleFencesCommand:
                ToggleFences?.Invoke();
                break;
            case NewFenceCommand:
                newFence?.Invoke(window);
                break;
            case MapFolderCommand:
                mapFolder?.Invoke(window);
                break;
            case RestartCommand:
                RestartDesktop();
                break;
            case ExitCommand:
                ExitDesktop();
                break;
        }
    }

    public void ExitDesktop()
    {
        if (host == 0)
            PostQuitMessage(0);
        else
            PostMessageW(host, 0x10, 0, 0);
    }

    public void RestartDesktop()
    {
        if (restart is null)
            return;
        restart();
        PostMessageW(host, 0x10, 0, 0);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public uint Size, Style;
        public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> Procedure;
        public int ClassExtra, WindowExtra;
        public nint Module, Icon, Cursor, Background, Menu;
        public char* Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        public fixed char Tip[128];
        public uint State, StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char Title[64];
        public uint InfoFlags;
        public Guid IconGuid;
        public nint BalloonIcon;
    }

    private static bool NotifyShell(uint operation, ref IconData data)
    {
        nint shell = LoadLibraryExW("shell32.dll", 0, 0x00000800); // LOAD_LIBRARY_SEARCH_SYSTEM32
        if (shell == 0)
            return false;

        try
        {
            nint export = GetProcAddress(shell, "Shell_NotifyIconW");
            if (export == 0)
                return false;
            var notify = (delegate* unmanaged[Stdcall]<uint, IconData*, int>)export;
            fixed (IconData* payload = &data)
                return notify(operation, payload) != 0;
        }
        finally { FreeLibrary(shell); }
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint LoadLibraryExW(string name, nint file, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
    private static extern nint GetProcAddress(nint module, string name);
    [DllImport("kernel32", ExactSpelling = true)] private static extern bool FreeLibrary(nint module);
    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)] private static extern ushort RegisterClassExW(ref WindowClass wc);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool UnregisterClassW(string name, nint module);
    [DllImport("user32", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateWindowExW(uint ex, string name, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint param);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DefWindowProcW(nint hwnd, uint msg, nuint wp, nint lp);
    [DllImport("user32")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32")] private static extern nint CreatePopupMenu();
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool AppendMenuW(nint menu, uint flags, nuint id, string? text);
    [DllImport("user32")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] private static extern uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint owner, nint rect);
    [DllImport("user32", ExactSpelling = true)] private static extern bool PostMessageW(nint hwnd, uint msg, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern bool KillTimer(nint hwnd, nuint id);
    [DllImport("user32")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32")] private static extern void PostQuitMessage(int exitCode);
}
