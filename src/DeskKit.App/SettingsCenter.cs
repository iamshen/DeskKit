using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Rules;
using DeskKit.Core.Layouts;
using DeskKit.Core.Settings;
using DeskKit.Shell.Desktop;
using DeskKit.Widgets;
using Microsoft.Win32;

namespace DeskKit.App;

internal sealed unsafe partial class SettingsCenter(string directory, Action<CalendarDisplay> apply, TrayIcon? tray,
    Action<string?>? configureSync, QuickSearchSession? search, Action<TodoDisplay>? applyTodoDisplay,
    Action<DesktopClassifier>? applyRules, Action<LayoutStore>? applyAppearance, Action? layoutRestored, bool? portableMode, Action<bool, bool>? applyDesktopDoubleClick)
{
    private const int SyncFolderId = 201, PickFolderId = 202, SynchronizeId = 203, SyncStatusId = 204;
    private const int TodoFoldId = 205, ReminderSoundId = 206;
    private static nint active;
    private CalendarDisplay initial;
    private TodoDisplay todoDisplay;
    private WidgetReminderSound reminderSound;
    private bool loginEnabled;
    private bool preferEverything;
    private string[] roots = [];
    private string? syncFolder;
    private static string Executable => Environment.ProcessPath ?? throw new InvalidOperationException("无法获取程序路径。");

    public static void Show(nint owner, string directory, Action<CalendarDisplay> apply, TrayIcon? tray = null,
        Action<string?>? configureSync = null, QuickSearchSession? search = null, bool previewSearch = false,
        Action<TodoDisplay>? applyTodoDisplay = null, Action<DesktopClassifier>? applyRules = null,
        Action<LayoutStore>? applyAppearance = null, Action? layoutRestored = null, bool? portableMode = null, Action<bool, bool>? applyDesktopDoubleClick = null)
    {
        TrayIcon.CancelIdleReclaim();
        if (active != 0) { SetForegroundWindow(active); return; }
        try
        {
            var document = SettingsDocument.Read(directory);
            var center = new SettingsCenter(directory, apply, tray, configureSync, search, applyTodoDisplay, applyRules, applyAppearance, layoutRestored, portableMode, applyDesktopDoubleClick)
            {
                originalConflictDetection = DesktopConflictSettings.FromDocument(document),
                initial = CalendarDisplay.FromDocument(document),
                loginEnabled = LoginStartup.IsEnabled(Registry.CurrentUser, Executable),
                roots = tray?.HasSearch == true ? FileSearchRoots.FromDocument(document) : [],
                preferEverything = tray?.HasSearch == true && FileSearchRoots.PreferEverything(document, previewSearch),
                syncFolder = WidgetSyncFolder.FromDocument(document), todoDisplay = TodoDisplay.FromDocument(document),
                reminderSound = WidgetReminderSound.FromDocument(document), noteDefaults = NoteDefaults.FromDocument(document) };
            using var template = center.BuildInitialDialog();
            var state = GCHandle.Alloc(center);
            try
            {
                fixed (byte* buffer = template.Bytes())
                    if (DialogBoxIndirectParamW(GetModuleHandleW(null), buffer, owner, &Proc, GCHandle.ToIntPtr(state)) == -1)
                        throw new Win32Exception();
            }
            finally
            {
                center.CancelIndexRebuild();
                center.ReleaseSettingsAppearance();
                active = 0;
                state.Free();
                TrayIcon.ScheduleIdleReclaim();
            }
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            WindowIcon.Message(owner, error.Message, "设置中心", 0x10);
        }
    }

    private void Save(nint hwnd)
    {
        SaveAppearance(hwnd);
        SaveDesktopDoubleClick(hwnd);
        if (HasPage(SearchPage))
            SaveSearch(hwnd);
        SaveRulesPolicy(hwnd);
        SaveDesktopMenu(hwnd);
        SaveConflictDetection(hwnd);
        if (HasPage(WidgetsPage))
            SaveWidgets(hwnd);

        bool startAtLogin = IsDlgButtonChecked(hwnd, 104) == 1;
        if (startAtLogin != loginEnabled)
        {
            LoginStartup.SetEnabled(Registry.CurrentUser, Executable, startAtLogin);
            loginEnabled = startAtLogin;
        }
    }

    private void SaveSearch(nint hwnd)
    {
        if (tray?.HasSearch == true)
        {
            int size = GetWindowTextLengthW(GetDlgItem(hwnd, 108)) + 1;
            var rootText = new char[size];
            string[] nextRoots;
            fixed (char* rootBuffer = rootText)
                nextRoots = FileSearchRoots.ParseLines(new string(rootBuffer, 0, GetDlgItemTextW(hwnd, 108, rootBuffer, size)));
            char* buffer = stackalloc char[128];
            int length = GetDlgItemTextW(hwnd, 106, buffer, 128);
            string requested = new(buffer, 0, length);
            if (requested != tray.SearchShortcut) tray.ChangeSearchShortcut(directory, requested);
            bool nextPreference = IsDlgButtonChecked(hwnd, 109) == 1;
            bool rootsChanged = !nextRoots.SequenceEqual(roots, StringComparer.OrdinalIgnoreCase);
            bool preferenceChanged = nextPreference != preferEverything;
            if (rootsChanged || preferenceChanged)
            {
                FileSearchRoots.Save(directory, rootsChanged ? nextRoots : null, preferenceChanged ? nextPreference : null);
                roots = nextRoots;
                preferEverything = nextPreference;
                search?.Close();
            }
        }
        if (tray?.CanConfigureNoteHotkey == true)
        {
            string noteChord = ReadControlText(hwnd, NoteHotkeyFieldId).Trim();
            if (noteChord != tray.NewNoteShortcut)
                tray.ChangeNoteHotkey(directory, noteChord);
        }
        if (tray?.CanConfigureVisibilityHotkey == true)
        {
            string visibilityChord = ReadControlText(hwnd, VisibilityHotkeyFieldId).Trim();
            if (visibilityChord != tray.VisibilityShortcut)
                tray.ChangeVisibilityHotkey(directory, visibilityChord);
        }
    }

    private void SaveWidgets(nint hwnd)
    {
        SaveFolder(ReadFolder(hwnd, verify: false));
        var value = new CalendarDisplay(IsDlgButtonChecked(hwnd, 101) == 1, IsDlgButtonChecked(hwnd, 102) == 1);
        SaveNoteDefaults(hwnd);
        var nextTodoDisplay = new TodoDisplay(IsDlgButtonChecked(hwnd, TodoFoldId) == 1);
        if (nextTodoDisplay != todoDisplay)
        {
            nextTodoDisplay.Save(directory);
            todoDisplay = nextTodoDisplay;
            applyTodoDisplay?.Invoke(nextTodoDisplay);
        }
        var nextReminderSound = new WidgetReminderSound(IsDlgButtonChecked(hwnd, ReminderSoundId) == 1);
        if (nextReminderSound != reminderSound)
        {
            nextReminderSound.Save(directory);
            reminderSound = nextReminderSound;
            tray?.ApplyReminderSound(nextReminderSound);
        }
        if (value != initial)
        {
            value.Save(directory);
            initial = value;
            apply(value);
        }
    }

    private void RestoreNativeDesktop(nint hwnd)
    {
        if (tray?.HasDesktopHost != true)
            return;
        EndDialog(hwnd, 0);
        tray.ExitDesktop();
    }

    private void SaveFolder(string? folder)
    {
        if (folder != syncFolder)
        {
            if (folder is not null)
                folder = WidgetSync.NormalizeDirectory(folder);
            WidgetSyncFolder.Save(directory, folder);
            syncFolder = folder;
            configureSync?.Invoke(folder);
        }
    }

    private void Synchronize(nint hwnd, string? folder)
    {
        if (folder is null)
        {
            SetWindowTextW(GetDlgItem(hwnd, SyncStatusId), "请先选择同步目录。");
            return;
        }
        SaveFolder(folder);
        var result = new WidgetSync(directory).Synchronize(folder);
        if (result == WidgetSyncResult.PendingImport && tray?.HasLiveWidgetSync == true)
            tray?.WakeWidgetSync();
        string status = result switch
        {
            WidgetSyncResult.Published => "已发布本机快照。",
            WidgetSyncResult.Current => "本机和同步目录已一致。",
            WidgetSyncResult.PendingImport => PendingImportStatus,
            WidgetSyncResult.Conflict => "有冲突。两端数据和快照均已保留。",
            _ => "暂无可同步的轻办公数据。"
        };
        SetWindowTextW(GetDlgItem(hwnd, SyncStatusId), status);
    }

    private bool HasPendingImport() => new WidgetSync(directory).HasPending;
    private string PendingImportStatus => tray?.HasLiveWidgetSync == true
        ? "已找到新快照。编辑结束并关闭设置后自动导入。"
        : "已找到新快照。下次启动 DeskKit 时导入。";

    private static string? ReadFolder(nint hwnd, bool verify)
    {
        nint field = GetDlgItem(hwnd, SyncFolderId);
        var buffer = new char[GetWindowTextLengthW(field) + 1];
        string path;
        fixed (char* text = buffer)
            path = new string(text, 0, GetWindowTextW(field, text, buffer.Length)).Trim();
        return path.Length == 0 ? null : verify ? WidgetSync.NormalizeDirectory(path) : path;
    }

    internal static bool IsSettingsError(Exception error) => error is InvalidDataException or ArgumentException or
        System.Security.SecurityException or System.Text.Json.JsonException || TodoPanel.IsOperationError(error);

    private void InitializeWidgets(nint hwnd)
    {
        CheckDlgButton(hwnd, 101, initial.Lunar ? 1u : 0u);
        CheckDlgButton(hwnd, 102, initial.Holidays ? 1u : 0u);
        CheckDlgButton(hwnd, TodoFoldId, todoDisplay.AutoCollapseCompleted ? 1u : 0u);
        CheckDlgButton(hwnd, ReminderSoundId, reminderSound.Enabled ? 1u : 0u);
        InitializeNoteDefaults(hwnd);
        SetWindowTextW(GetDlgItem(hwnd, SyncFolderId), syncFolder ?? "");
        if (HasPendingImport())
            SetWindowTextW(GetDlgItem(hwnd, SyncStatusId), PendingImportStatus);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Proc(nint hwnd, uint message, nuint wp, nint lp)
    {
        int offset = 2 * IntPtr.Size;
        if (message == 0x2B && wp == NavigationId)
        {
            nint navigationState = GetWindowLongPtrW(hwnd, offset);
            bool detailPage = navigationState != 0 && ((SettingsCenter)GCHandle.FromIntPtr(navigationState).Target!).selectedPage > AboutPage;
            DrawNavigation(*(NavigationItem*)lp, detailPage);
            return 1;
        }
        if (message == 0x110)
        {
            WindowIcon.Apply(hwnd);
            NativeControls.Attach(hwnd);
            active = hwnd;
            SetWindowLongPtrW(hwnd, offset, lp);
            var center = (SettingsCenter)GCHandle.FromIntPtr(lp).Target!;
            CheckDlgButton(hwnd, 104, center.loginEnabled ? 1u : 0u);
            CheckDlgButton(hwnd, ConflictDetectionSettingId, center.originalConflictDetection ? 1u : 0u);
            center.sidebarBrush = CreateSolidBrush(SidebarColor);
            center.InitializeNavigation(hwnd);
            return 1;
        }
        bool footerButton = message == 0x135 && (lp == GetDlgItem(hwnd, 1) || lp == GetDlgItem(hwnd, 2) ||
            lp == GetDlgItem(hwnd, RestoreNativeDesktopId));
        if (message is 0x14 or 0x134 or RefreshDpiMessage || footerButton)
        {
            nint appearanceState = GetWindowLongPtrW(hwnd, offset);
            if (appearanceState != 0)
            {
                var center = (SettingsCenter)GCHandle.FromIntPtr(appearanceState).Target!;
                if (message == 0x14) // WM_ERASEBKGND
                {
                    center.DrawSettingsBackground(hwnd, (nint)wp);
                    return 1;
                }
                if (footerButton || (message == 0x134 && lp == GetDlgItem(hwnd, NavigationId)))
                {
                    nint brush = center.SidebarBrush;
                    if (brush != 0)
                    {
                        SetBkColor((nint)wp, SystemContrast() ? GetSysColor(5) : SidebarColor);
                        return brush;
                    }
                }
                if (message == RefreshDpiMessage)
                {
                    center.ApplySettingsFonts(hwnd);
                    foreach (int id in new[] { ThemeModeId, MaterialId, PaletteId, IconSizeId, EdgeDistanceId, DelayId,
                        TextSizeId, FontFamilyId, NoteDefaultColorId, NoteDefaultSizeId })
                    {
                        nint combo = GetDlgItem(hwnd, id);
                        if (combo != 0) NativeControls.SizeRows(combo, true);
                    }
                    nint navigation = GetDlgItem(hwnd, NavigationId);
                    SendMessageW(navigation, 0x1A0, 0, (nint)(36 * GetDpiForWindow(hwnd) / 96));
                    InvalidateRect(hwnd, 0, true);
                    InvalidateRect(navigation, 0, true);
                    return 1;
                }
            }
        }
        if (message == 0x2E0) // Let the system resize the native dialog before refreshing its custom metrics.
            PostMessageW(hwnd, RefreshDpiMessage, 0, 0);
        if (message is 0x136 or 0x138 or 0x135) // dialog, static text and buttons
        {
            if (message == 0x138 && lp == GetDlgItem(hwnd, PortableModeId) && !SystemContrast())
                SetTextColor((nint)wp, 0x695443);
            SetBkColor((nint)wp, GetSysColor(5));
            return GetSysColorBrush(5); // COLOR_WINDOW, including high contrast
        }
        if (message == 0x10 || (message == 0x111 && wp == 2))
        {
            EndDialog(hwnd, 0);
            return 1;
        }
        bool rebuildTick = message == 0x113 && wp == RebuildTimer;
        bool ruleDrag = dragListMessage != 0 && message == dragListMessage && wp == RuleListId;
        bool sliderMoved = message == 0x114 && lp != 0 && lp == GetDlgItem(hwnd, SliderId);
        if (!rebuildTick && !ruleDrag && !sliderMoved && message != 0x111) return 0;
        nint state = GetWindowLongPtrW(hwnd, offset);
        if (state == 0)
            return 0;
        try
        {
            var center = (SettingsCenter)GCHandle.FromIntPtr(state).Target!;
            if (sliderMoved)
            {
                int position = (int)SendMessageW(lp, 0x400, 0, 0); // TBM_GETPOS
                SetWindowTextW(GetDlgItem(hwnd, 241), position.ToString());
                return 1;
            }
            if (wp is (0x300u << 16 | 241u) or (1u << 16 | ThemeModeId) or (1u << 16 | PaletteId))
                center.SyncOpacitySlider(hwnd);
            if (ruleDrag)
                return center.HandleRuleDrag(hwnd, (DragListInfo*)lp);
            if (rebuildTick)
            {
                center.FinishIndexRebuild(hwnd);
                return 1;
            }
            switch (wp)
            {
                case RestoreAppearanceId:
                    center.RestoreAppearance(hwnd);
                    return 1;
                case RestoreNativeDesktopId:
                    center.RestoreNativeDesktop(hwnd);
                    break;
                case OpenDataDirectoryId:
                    center.OpenDataDirectory();
                    break;
                case ExportLayoutBackupId:
                    center.ExportLayoutBackup(hwnd);
                    break;
                case ImportLayoutBackupId:
                    center.ImportLayoutBackup(hwnd);
                    break;
                case DesktopDoubleClickId:
                    EnableWindow(GetDlgItem(hwnd, DoubleClickWidgetsId), IsDlgButtonChecked(hwnd, DesktopDoubleClickId) == 1);
                    return 1;
                case PageSelectionChanged:
                    center.ShowSelectedPage(hwnd);
                    break;
                case AppearanceButtonId:
                case WidgetsButtonId:
                    center.ShowPage(hwnd, wp == AppearanceButtonId ? AppearancePage : WidgetsPage);
                    break;
                case RebuildId:
                    center.StartIndexRebuild(hwnd);
                    break;
                case PickFolderId:
                    string? initial = ReadFolder(hwnd, verify: false);
                    string? path = FolderPicker.Pick(hwnd, Directory.Exists(initial) ? initial : null, "选择轻办公同步目录");
                    if (path is not null)
                        SetWindowTextW(GetDlgItem(hwnd, SyncFolderId), path);
                    break;
                case SynchronizeId:
                    center.Synchronize(hwnd, ReadFolder(hwnd, verify: true));
                    break;
                case 1:
                    center.Save(hwnd);
                    EndDialog(hwnd, 1);
                    break;
                default:
                    return center.selectedPage == RulesPage && center.RuleCommand(hwnd, wp) ? 1 : 0;
            }
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            string title = wp switch
            {
                OpenDataDirectoryId => "无法打开数据目录",
                ExportLayoutBackupId => "无法导出备份",
                ImportLayoutBackupId => "无法导入备份",
                PageSelectionChanged => "无法打开设置页",
                _ => "无法保存设置"
            };
            WindowIcon.Message(hwnd, error.Message, title, 0x10);
        }
        return 1;
    }

    [DllImport("user32", ExactSpelling = true)] private static extern int GetDlgItemTextW(nint hwnd, int id, char* buffer, int count);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextLengthW(nint hwnd);
    [DllImport("user32")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint data);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32")] private static extern nint GetSysColorBrush(int index);
    [DllImport("user32")] private static extern uint GetSysColor(int index);
    [DllImport("gdi32")] private static extern uint SetBkColor(nint dc, uint color);
    [DllImport("user32")] private static extern bool EndDialog(nint hwnd, nint result);
    [DllImport("user32")] private static extern bool CheckDlgButton(nint hwnd, int id, uint state);
    [DllImport("user32")] private static extern uint IsDlgButtonChecked(nint hwnd, int id);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint hwnd, char* buffer, int count);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool SetWindowTextW(nint hwnd, string text);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
}
