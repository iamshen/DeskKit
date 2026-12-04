using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Settings;
using DeskKit.Shell.Desktop;
using Microsoft.Win32;

namespace DeskKit.App;

internal sealed unsafe class SettingsCenter(string directory, Action<CalendarDisplay> apply, TrayIcon? tray)
{
    private static nint active;
    private CalendarDisplay initial;
    private bool loginEnabled;
    private string[] roots = [];
    private static string Executable => Environment.ProcessPath ?? throw new InvalidOperationException("无法获取程序路径。");

    public static void Show(nint owner, string directory, Action<CalendarDisplay> apply, TrayIcon? tray = null)
    {
        if (active != 0) { SetForegroundWindow(active); return; }
        try
        {
            var center = new SettingsCenter(directory, apply, tray) { initial = CalendarDisplay.Read(directory),
                loginEnabled = LoginStartup.IsEnabled(Registry.CurrentUser, Executable),
                roots = tray is null ? [] : FileSearchRoots.Read(directory) };
            using var template = new NativeDialogTemplate("设置中心", 204, (short)(tray is null ? 142 : 237), (ushort)(tray is null ? 7 : 11));
            const uint child = 0x50000000, tab = 0x10000;
            template.Item(8, 8, 185, 12, 103, 0x82, "常规设置", child);
            template.Item(8, 25, 185, 16, 104, 0x80, "登录 Windows 时启动桌匣", child | tab | 3);
            template.Item(8, 47, 185, 12, 100, 0x82, "轻办公组件", child);
            template.Item(8, 65, 185, 16, 101, 0x80, "显示农历与节气", child | tab | 3);
            template.Item(8, 84, 185, 16, 102, 0x80, "显示节假日和调休上班标记", child | tab | 3);
            if (tray is not null)
            {
                template.Item(8, 108, 185, 12, 105, 0x82, "快捷搜索组合键", child);
                template.Item(8, 122, 185, 15, 106, 0x81, tray.SearchShortcut, child | tab | 0x80, 0x200);
                template.Item(8, 145, 185, 12, 107, 0x82, "本地索引目录（每行一个，留空关闭）", child);
                template.Item(8, 159, 185, 46, 108, 0x81, string.Join(Environment.NewLine, center.roots),
                    child | tab | 0x002010c4, 0x200);
            }
            short buttonsY = (short)(tray is null ? 116 : 213);
            template.Item(94, buttonsY, 49, 18, 1, 0x80, "保存", child | tab | 1);
            template.Item(147, buttonsY, 49, 18, 2, 0x80, "取消", child | tab);
            var state = GCHandle.Alloc(center);
            try
            {
                fixed (byte* buffer = template.Bytes())
                    if (DialogBoxIndirectParamW(GetModuleHandleW(null), buffer, owner, &Proc, GCHandle.ToIntPtr(state)) == -1)
                        throw new Win32Exception();
            }
            finally { active = 0; state.Free(); }
        }
        catch (Exception error) when (error is InvalidDataException or System.Security.SecurityException || TodoPanel.IsOperationError(error))
        {
            MessageBoxW(owner, error.Message, "设置中心", 0x10);
        }
    }

    private void Save(nint hwnd, CalendarDisplay value, bool startAtLogin)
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
            if (!nextRoots.SequenceEqual(roots, StringComparer.OrdinalIgnoreCase))
            {
                FileSearchRoots.Save(directory, nextRoots);
                roots = nextRoots;
            }
        }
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
            return 1;
        }
        if (message == 0x10 || (message == 0x111 && wp == 2))
        {
            EndDialog(hwnd, 0);
            return 1;
        }
        if (message != 0x111 || wp != 1) return 0;
        try
        {
            var center = (SettingsCenter)GCHandle.FromIntPtr(GetWindowLongPtrW(hwnd, offset)).Target!;
            center.Save(hwnd, new(IsDlgButtonChecked(hwnd, 101) == 1, IsDlgButtonChecked(hwnd, 102) == 1), IsDlgButtonChecked(hwnd, 104) == 1);
            EndDialog(hwnd, 1);
        }
        catch (Exception error) when (error is InvalidDataException or System.Security.SecurityException || TodoPanel.IsOperationError(error))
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
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint hwnd, string message, string title, uint flags);
}
