using DeskKit.Core.Layouts;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal enum FenceMenuCommand : uint
{
    None,
    Back,
    Unmap,
    LockPosition
}

internal static partial class FenceMenu
{
    public static void Show(nint owner, int screenX, int screenY, bool canGoBack, bool mapped, FencePlacement placement, int iconSize)
    {
        nint menu = CreatePopupMenu();
        if (menu == 0)
            return;

        try
        {
            AddOptions(menu, "视图", FenceViewOption.Grid, ["图标网格", "紧凑列表"], placement.ViewMode == "list" ? 1 : 0);
            AddOptions(menu, "图标大小", FenceViewOption.Small, ["小（24）", "中（32）", "大（48）", "超大（64）"],
                iconSize switch { 24 => 0, 48 => 2, 64 => 3, _ => 1 });
            AddOptions(menu, "排序方式", FenceViewOption.Name, ["名称", "修改时间", "类型", "大小"], (int)placement.SortBy);
            AddOptions(menu, "排序方向", FenceViewOption.Ascending, ["升序", "降序"], placement.Descending ? 1 : 0);
            if (canGoBack)
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Back, "返回上一级");
            if (mapped)
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Unmap, "取消映射");
            AppendMenu(menu, placement.IsLocked ? 0x0008u : 0, (nuint)FenceMenuCommand.LockPosition, "锁定位置与大小");
            SetForegroundWindow(owner);
            TrackPopupMenu(menu, 0x0002, screenX, screenY, 0, owner, 0);
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private static void AddOptions(nint menu, string title, FenceViewOption first, string[] labels, int selected)
    {
        nint child = CreatePopupMenu();
        if (child == 0)
            return;
        for (int index = 0; index < labels.Length; index++)
            AppendMenu(child, index == selected ? 8u : 0u, (nuint)((uint)first + index), labels[index]);
        if (!AppendMenu(menu, 0x10, (nuint)child, title))
            DestroyMenu(child);
    }

    public static bool ConfirmUnmap(nint owner) =>
        MessageBox(owner, "取消映射后，原文件夹和其中的文件会保留。", "取消映射", 0x0124) == 6;

    public static void ShowError(nint owner, string message) => MessageBox(owner, message, "格子操作失败", 0x10);

    [LibraryImport("user32.dll")]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenu(nint menu, uint flags, nuint command, string name);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint owner, nint rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint flags);
}
