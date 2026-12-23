using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal enum FenceMenuCommand : uint
{
    None,
    Back,
    Unmap,
    LockPosition,
    ToggleCollapse,
    ToggleAutoCollapse,
    ToggleEdgeAutoHide,
    RollupDelay250,
    RollupDelay500,
    RollupDelay1000,
    EditOpacity,
    Retarget,
    OpenMappedRoot,
    Rename,
    Dissolve,
    NewTab,
    Search
}

internal static partial class FenceMenu
{
    internal static readonly (string? Key, string Name)[] Palettes =
    [
        (null, "跟随主题"), ("obsidian", "极夜曜黑"), ("mist", "经典雾白"), ("sky", "晴空浅蓝"),
        ("sage", "鼠尾草绿"), ("sand", "暖沙米灰"), ("indigo", "静谧靛蓝"),
        ("desktop-gray", "桌面灰"), ("desktop-red", "桌面红"), ("desktop-orange", "桌面橙"),
        ("desktop-green", "桌面绿"), ("desktop-cyan", "桌面青"), ("desktop-blue", "桌面蓝"), ("desktop-purple", "桌面紫")
    ];
    internal const uint FirstPaletteCommand = 200;

    public static void Show(nint owner, int screenX, int screenY, bool canGoBack, bool mapped, FencePlacement placement, int iconSize)
    {
        nint menu = CreatePopupMenu();
        if (menu == 0)
            return;

        try
        {
            AppendMenu(menu, 0, (nuint)FenceMenuCommand.Rename, "重命名格子…");
            AppendMenu(menu, 0, (nuint)FenceMenuCommand.NewTab, "新建标签页…");
            AppendMenu(menu, 0x800, 0, "");
            AddOptions(menu, "视图", (uint)FenceViewOption.Grid, ["图标网格", "紧凑列表"], placement.ViewMode == "list" ? 1 : 0);
            AddOptions(menu, "图标大小", (uint)FenceViewOption.Small, ["小（24）", "中（32）", "大（48）", "超大（64）"],
                iconSize switch { 24 => 0, 48 => 2, 64 => 3, _ => 1 });
            if (placement.ViewMode != "list")
                AddOptions(menu, "网格间距", (uint)FenceViewOption.SpacingDefault, ["默认", "增加 4 DIP", "增加 8 DIP"], placement.GridSpacing / 4);
            AddOptions(menu, "排序方式", (uint)FenceViewOption.Name, ["名称", "修改时间", "类型", "大小", "手动拖拽"],
                (int)placement.SortBy, finalCommand: (uint)FenceViewOption.Manual);
            if (placement.SortBy != FenceSort.Manual)
                AddOptions(menu, "排序方向", (uint)FenceViewOption.Ascending, ["升序", "降序"], placement.Descending ? 1 : 0);
            int preset = Array.FindIndex(Palettes, item => string.Equals(item.Key, placement.Theme?.Preset, StringComparison.OrdinalIgnoreCase));
            AddOptions(menu, "格子配色", FirstPaletteCommand, Palettes.Select(item => item.Key is null ? "跟随全局" : item.Name).ToArray(), preset);
            AppendMenu(menu, 0, (nuint)FenceMenuCommand.EditOpacity, "格子不透明度…");
            AddRollupMenu(menu, placement);
            if (canGoBack || mapped) AppendMenu(menu, 0x800, 0, "");
            if (canGoBack)
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Back, "返回上一级");
            if (mapped)
            {
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Search, "格内搜索…");
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.OpenMappedRoot, "打开原文件夹");
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Retarget, "更改映射路径…");
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Unmap, "取消映射");
            }
            AppendMenu(menu, 0x800, 0, "");
            AppendMenu(menu, placement.IsLocked ? 0x0008u : 0, (nuint)FenceMenuCommand.LockPosition, "锁定位置与大小");
            AppendMenu(menu, 0, (nuint)FenceMenuCommand.Dissolve, "解散格子…");
            SetForegroundWindow(owner);
            using var surface = new NativeControls.MenuSurface(owner, menu, screenX, screenY);
            TrackPopupMenu(menu, 0x0002, screenX, screenY, 0, owner, 0);
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private static void AddRollupMenu(nint menu, FencePlacement placement)
    {
        nint submenu = CreatePopupMenu();
        if (submenu == 0)
            return;

        AppendMenu(submenu, 0, (nuint)FenceMenuCommand.ToggleCollapse, placement.IsCollapsed ? "展开格子" : "收起格子");
        AppendMenu(submenu, placement.AutoCollapse ? 8u : 0, (nuint)FenceMenuCommand.ToggleAutoCollapse, "自动折叠");
        AppendMenu(submenu, placement.EdgeAutoHide ? 8u : 0, (nuint)FenceMenuCommand.ToggleEdgeAutoHide, "贴边自动隐藏");
        if (placement.AutoCollapse || placement.EdgeAutoHide)
        {
            int selected = placement.CollapseDelayMs switch { 250 => 0, 500 => 1, 1000 => 2, _ => -1 };
            AddOptions(submenu, "鼠标移出延迟", (uint)FenceMenuCommand.RollupDelay250, ["250 毫秒", "500 毫秒", "1 秒"], selected);
        }
        if (!AppendMenu(menu, 0x10, (nuint)submenu, "折叠与贴边"))
            DestroyMenu(submenu);
    }

    private static void AddOptions(nint menu, string title, uint first, string[] labels, int selected, uint? finalCommand = null)
    {
        nint child = CreatePopupMenu();
        if (child == 0)
            return;
        for (int index = 0; index < labels.Length; index++)
        {
            uint command = index == labels.Length - 1 && finalCommand.HasValue ? finalCommand.Value : first + (uint)index;
            AppendMenu(child, index == selected ? 8u : 0u, command, labels[index]);
        }
        if (!AppendMenu(menu, 0x10, (nuint)child, title))
            DestroyMenu(child);
    }

    public static bool ConfirmDissolve(nint owner, string title) =>
        WindowIcon.Prompt(owner, "解散格子", $"解散“{title}”？", "格子和其中的标签将移除。\n原目录中的文件会保留。", "解散格子", warning: true);

    public static bool ConfirmUnmap(nint owner) =>
        WindowIcon.Prompt(owner, "取消映射", "停止映射此文件夹？", "格子将不再显示此目录的内容。\n原文件夹和文件都会保留。", "停止映射", warning: true);

    public static void ShowError(nint owner, string message) => WindowIcon.Message(owner, message, "格子操作失败", 0x10);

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

}
