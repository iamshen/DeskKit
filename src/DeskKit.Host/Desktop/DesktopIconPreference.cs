using DeskKit.Core.Interop;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Desktop;

internal static partial class DesktopIconPreference
{
    private const uint SsfHideIcons = 0x4000;
    private const uint HideIconsBit = 1 << 12;
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;
    private const int GwlStyle = -16;
    private const int WsVisible = 0x10000000;
    private const int SwHide = 0;
    private const int SwShowNa = 8;

    public static bool CanTakeOver()
    {
        if (AreHidden())
        {
            return false;
        }

        var list = FindExplorerIconList(GetShellWindow());
        if (list == 0 || !HasVisibility(list, hidden: false))
        {
            throw new IOException("无法确认原生桌面图标当前可见。");
        }

        return true;
    }

    private static bool AreHidden()
    {
        var state = new ShellState();
        SHGetSetSettings(ref state, SsfHideIcons, false);
        return (state.Flags & HideIconsBit) != 0;
    }

    public static void Apply(bool hidden)
    {
        if (AreHidden() != hidden)
        {
            var state = new ShellState { Flags = hidden ? HideIconsBit : 0 };
            SHGetSetSettings(ref state, SsfHideIcons, true);
        }

        var shellWindow = GetShellWindow();
        if (shellWindow != 0)
        {
            SendMessageTimeout(shellWindow, WmSettingChange, 0, "ShellState", SmtoAbortIfHung, 200, out _);
        }

        if (AreHidden() != hidden)
        {
            throw new IOException("Windows 未应用原生桌面图标偏好。");
        }

        // Explorer can persist SSF_HIDEICONS without updating its current list view.
        var list = FindExplorerIconList(shellWindow);
        if (list == 0 || !ApplyWindowVisibility(list, hidden))
        {
            throw new IOException("无法确认 Explorer 已更新原生桌面图标的可见性。");
        }
        if (hidden) ClearHiddenSelection(list);
    }

    private static bool ApplyWindowVisibility(nint list, bool hidden)
    {
        if (HasVisibility(list, hidden))
        {
            return true;
        }

        return ShowWindowAsync(list, hidden ? SwHide : SwShowNa) &&
               SpinWait.SpinUntil(() =>
               {
                   // Explorer can synchronously notify the cross-process host child.
                   // Deliver sent messages and defer any queued close until recovery is released.
                   PeekMessage(out _, 0, 0, 0, 0);
                   DesktopManager.CheckForClose();
                   return FindExplorerIconList(GetShellWindow()) == list && HasVisibility(list, hidden);
               }, TimeSpan.FromSeconds(1));
    }

    private static bool HasVisibility(nint list, bool hidden)
    {
        var style = GetWindowLong(list, GwlStyle);
        return style != 0 && ((style & WsVisible) == 0) == hidden;
    }

    private static nint FindExplorerIconList(nint shellWindow)
    {
        if (shellWindow == 0 || GetWindowThreadProcessId(shellWindow, out var explorerId) == 0)
        {
            return 0;
        }

        nint result = 0;
        foreach (var rootClass in new[] { "Progman", "WorkerW" })
        {
            nint root = 0;
            while ((root = FindWindowEx(0, root, rootClass, null)) != 0)
            {
                if (GetWindowThreadProcessId(root, out var rootId) == 0 || rootId != explorerId)
                {
                    continue;
                }

                var view = FindWindowEx(root, 0, "SHELLDLL_DefView", null);
                var list = view == 0 ? 0 : FindWindowEx(view, 0, "SysListView32", null);
                if (list == 0 || GetWindowThreadProcessId(view, out var viewId) == 0 || viewId != explorerId ||
                    GetWindowThreadProcessId(list, out var listId) == 0 || listId != explorerId)
                {
                    continue;
                }

                if (result != 0 || FindWindowEx(view, list, "SysListView32", null) != 0)
                {
                    return 0;
                }

                result = list;
            }
        }

        return result;
    }

    // SHELLSTATE uses a 32-bit flag word followed by 28 bytes of other settings.
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct ShellState
    {
        [FieldOffset(0)]
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int PointX, PointY;
        public uint Private;
    }

    private static unsafe void SHGetSetSettings(ref ShellState state, uint mask, bool set)
    {
        nint shell = SystemShell.Load();
        if (shell == 0)
            throw new IOException("无法加载 Windows 桌面图标偏好。");
        try
        {
            if (!NativeLibrary.TryGetExport(shell, "SHGetSetSettings", out nint export))
                throw new IOException("Windows 未提供桌面图标偏好接口。");
            var settings = (delegate* unmanaged[Stdcall]<ShellState*, uint, int, void>)export;
            fixed (ShellState* pointer = &state)
                settings(pointer, mask, set ? 1 : 0);
        }
        finally { SystemShell.Free(shell); }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetShellWindow();

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SendMessageTimeout(nint window, uint message, nuint wParam, string? lParam, uint flags, uint timeout, out nuint result);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string? className, string? title);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(nint window, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(nint window, int command);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessage(out Message message, nint window, uint minimum, uint maximum, uint mode);
}
