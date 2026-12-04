using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Settings;
using DeskKit.Shell.Desktop;
using DeskKit.Widgets;
using Microsoft.Win32;

namespace DeskKit.App;

internal sealed unsafe partial class SettingsCenter(string directory, Action<CalendarDisplay> apply, TrayIcon? tray,
    Action<string?>? configureSync, QuickSearchSession? search)
{
    private const int SyncFolderId = 201, PickFolderId = 202, SynchronizeId = 203, SyncStatusId = 204;
    private static nint active;
    private CalendarDisplay initial;
    private bool loginEnabled;
    private bool preferEverything;
    private string[] roots = [];
    private string? syncFolder;
    private static string Executable => Environment.ProcessPath ?? throw new InvalidOperationException("无法获取程序路径。");

    public static void Show(nint owner, string directory, Action<CalendarDisplay> apply, TrayIcon? tray = null,
        Action<string?>? configureSync = null, QuickSearchSession? search = null, bool previewSearch = false)
    {
        if (active != 0) { SetForegroundWindow(active); return; }
        try
        {
            var center = new SettingsCenter(directory, apply, tray, configureSync, search) { initial = CalendarDisplay.Read(directory),
                loginEnabled = LoginStartup.IsEnabled(Registry.CurrentUser, Executable),
                roots = tray is null ? [] : FileSearchRoots.Read(directory),
                preferEverything = tray is not null && FileSearchRoots.PreferEverything(directory, previewSearch),
                syncFolder = WidgetSyncFolder.Read(directory) };
            bool canRebuild = tray is not null && search is not null;
            using var template = new NativeDialogTemplate("设置中心", 254,
                (short)(tray is null ? 197 : canRebuild ? 335 : 311), (ushort)(tray is null ? 12 : canRebuild ? 19 : 17));
            const uint child = 0x50000000, tab = 0x10000;
            template.Item(8, 8, 185, 12, 103, 0x82, "常规设置", child);
            template.Item(8, 25, 185, 16, 104, 0x80, "登录 Windows 时启动桌匣", child | tab | 3);
            template.Item(8, 47, 185, 12, 100, 0x82, "轻办公组件", child);
            template.Item(8, 65, 185, 16, 101, 0x80, "显示农历与节气", child | tab | 3);
            template.Item(8, 84, 185, 16, 102, 0x80, "显示节假日和调休上班标记", child | tab | 3);
            template.Item(8, 105, 230, 12, 200, 0x82, "轻办公同步目录", child);
            template.Item(8, 120, 178, 15, SyncFolderId, 0x81, "", child | tab | 0x80, 0x200);
            template.Item(192, 119, 54, 17, PickFolderId, 0x80, "选择目录…", child | tab);
            template.Item(8, 141, 54, 17, SynchronizeId, 0x80, "立即同步", child | tab);
            template.Item(69, 140, 177, 32, SyncStatusId, 0x82, "", child);
            if (tray is not null)
            {
                template.Item(8, 174, 230, 12, 105, 0x82, "快捷搜索组合键", child);
                template.Item(8, 188, 238, 15, 106, 0x81, tray.SearchShortcut, child | tab | 0x80, 0x200);
                template.Item(8, 207, 238, 16, 109, 0x80, "优先使用 Everything", child | tab | 3);
                template.Item(8, 231, 230, 12, 107, 0x82, "本地索引目录（每行一个，留空关闭）", child);
                template.Item(8, 245, 238, 37, 108, 0x81, string.Join(Environment.NewLine, center.roots),
                    child | tab | 0x002010c4, 0x200);
                if (canRebuild)
                {
                    template.Item(8, 287, 92, 18, RebuildId, 0x80, "重建本地索引", child | tab);
                    template.Item(106, 290, 140, 13, RebuildStatusId, 0x82, "", child);
                }
            }
            short buttonsY = (short)(tray is null ? 172 : canRebuild ? 311 : 287);
            template.Item(144, buttonsY, 49, 18, 1, 0x80, "保存", child | tab | 1);
            template.Item(197, buttonsY, 49, 18, 2, 0x80, "取消", child | tab);
            var state = GCHandle.Alloc(center);
            try
            {
                fixed (byte* buffer = template.Bytes())
                    if (DialogBoxIndirectParamW(GetModuleHandleW(null), buffer, owner, &Proc, GCHandle.ToIntPtr(state)) == -1)
                        throw new Win32Exception();
            }
            finally { center.CancelIndexRebuild(); active = 0; state.Free(); }
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            MessageBoxW(owner, error.Message, "设置中心", 0x10);
        }
    }

    private void Save(nint hwnd, CalendarDisplay value, bool startAtLogin, string? folder)
    {
        if (tray is not null)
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
        SaveFolder(folder);
        if (value != initial)
        {
            value.Save(directory);
            initial = value;
            apply(value);
        }
        if (startAtLogin != loginEnabled)
        {
            LoginStartup.SetEnabled(Registry.CurrentUser, Executable, startAtLogin);
            loginEnabled = startAtLogin;
        }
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
        string status = new WidgetSync(directory).Synchronize(folder) switch
        {
            WidgetSyncResult.Published => "已发布本机快照。",
            WidgetSyncResult.Current => "本机和同步目录已一致。",
            WidgetSyncResult.RestartToImport => "已找到新快照。下次启动桌匣时导入。",
            WidgetSyncResult.Conflict => "有冲突。两端数据和快照均已保留。",
            _ => "暂无可同步的轻办公数据。"
        };
        SetWindowTextW(GetDlgItem(hwnd, SyncStatusId), status);
    }

    private bool HasPendingImport() => new WidgetSync(directory).HasPending;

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

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Proc(nint hwnd, uint message, nuint wp, nint lp)
    {
        int offset = 2 * IntPtr.Size;
        if (message == 0x110)
        {
            active = hwnd;
            SetWindowLongPtrW(hwnd, offset, lp);
            var center = (SettingsCenter)GCHandle.FromIntPtr(lp).Target!;
            CheckDlgButton(hwnd, 104, center.loginEnabled ? 1u : 0u);
            CheckDlgButton(hwnd, 101, center.initial.Lunar ? 1u : 0u);
            CheckDlgButton(hwnd, 102, center.initial.Holidays ? 1u : 0u);
            SetWindowTextW(GetDlgItem(hwnd, SyncFolderId), center.syncFolder ?? "");
            if (center.HasPendingImport())
                SetWindowTextW(GetDlgItem(hwnd, SyncStatusId), "已找到新快照。下次启动桌匣时导入。");
            if (GetDlgItem(hwnd, 109) != 0) CheckDlgButton(hwnd, 109, center.preferEverything ? 1u : 0u);
            return 1;
        }
        if (message == 0x10 || (message == 0x111 && wp == 2))
        {
            EndDialog(hwnd, 0);
            return 1;
        }
        bool rebuildTick = message == 0x113 && wp == RebuildTimer;
        if (!rebuildTick && (message != 0x111 || wp is not (1 or PickFolderId or SynchronizeId or RebuildId))) return 0;
        try
        {
            var center = (SettingsCenter)GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, offset)).Target!;
            if (rebuildTick)
            {
                center.FinishIndexRebuild(hwnd);
                return 1;
            }
            switch (wp)
            {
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
                    center.Save(hwnd, new(IsDlgButtonChecked(hwnd, 101) == 1, IsDlgButtonChecked(hwnd, 102) == 1),
                        IsDlgButtonChecked(hwnd, 104) == 1, ReadFolder(hwnd, verify: false));
                    EndDialog(hwnd, 1);
                    break;
            }
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            MessageBoxW(hwnd, error.Message, "无法保存设置", 0x10);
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
    [DllImport("user32")] private static extern bool EndDialog(nint hwnd, nint result);
    [DllImport("user32")] private static extern bool CheckDlgButton(nint hwnd, int id, uint state);
    [DllImport("user32")] private static extern uint IsDlgButtonChecked(nint hwnd, int id);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint hwnd, char* buffer, int count);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool SetWindowTextW(nint hwnd, string text);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint hwnd, string message, string title, uint flags);
}
