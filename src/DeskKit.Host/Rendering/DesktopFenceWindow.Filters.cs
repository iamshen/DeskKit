using DeskKit.Core.Rules;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    internal static readonly string[] CategoryNames = ["全部", "文档", "文件夹", "图片", "其他"];
    private IReadOnlyList<FenceItem> allItems = [];
    private int category;
    private string filterText = "";
    internal const float CategoryHeight = 28;
    // 文件夹 has three full-width characters; the text bounds reserve 2 DIP on each side.
    internal static bool CompactCategoryLayout(float width, int textSize) =>
        width < CategoryNames.Length * (3 * textSize + 4);

    private readonly bool categoryFilters;
    public int CategoryFilter => category;
    public string SearchFilter => filterText;
    public string? SelectedPath => selection >= 0 && selection < items.Count ? items[selection].FullPath : null;
    public event Action? SearchRequested;
    public event Action? LockRequested;
    public event Action? ViewRequested;

    public void RestoreFilter(int nextCategory, string query, string? selectedPath)
    {
        category = nextCategory;
        filterText = query;
        UpdateCategoryNames();
        ApplyFilter(selectedPath, resetScroll: true);
    }

    public void SetSearchFilter(string query) => RestoreFilter(category, query, SelectedPath);

    private void ShowCategoryMenu()
    {
        nint menu = CreatePopupMenu();
        if (menu == 0)
            return;
        try
        {
            for (int index = 0; index < CategoryNames.Length; index++)
                AppendMenuW(menu, index == category ? 8u : 0, (nuint)index + 1, CategoryNames[index]);
            Point anchor = new() { X = HeaderPixels(FenceTokens.Padding), Y = HeaderPixels(CategoryTop + CategoryHeight) };
            if (!ClientToScreen(Hwnd, ref anchor))
                return;
            SetForegroundWindow(Hwnd);
            uint command = TrackPopupMenu(menu, 0x102, anchor.X, anchor.Y, 0, Hwnd, 0);
            if (command > 0 && command <= CategoryNames.Length)
                RestoreFilter((int)command - 1, filterText, SelectedPath);
        }
        finally { DestroyMenu(menu); }
    }

    private bool Matches(FenceItem item)
    {
        if (filterText.Length != 0 && !item.Name.Contains(filterText, StringComparison.OrdinalIgnoreCase)) return false;
        if (category == 0) return true;
        string? target = DesktopClassifier.Default.Classify(item.Name, (item.Attributes & FileAttributes.Directory) != 0).TargetFenceId;
        return category == (target switch
        {
            "fence-docs-01" => 1,
            "fence-folders" => 2,
            "fence-images-02" => 3,
            _ => 4
        });
    }

    private void ApplyFilter(string? selectedPath, bool resetScroll, bool acceptPrefetch = false)
    {
        items = category == 0 && filterText.Length == 0 ? allItems : allItems.Where(Matches).ToArray();
        if (resetScroll)
        {
            scroll = scrollStart = scrollTarget = 0;
            KillTimer(Hwnd, ScrollTimer);
        }
        if (acceptPrefetch)
        {
            var (first, last) = VisibleItemRange(Cells());
            icons.AcceptPrefetch(items, first, last);
        }
        selection = -1;
        if (selectedPath is not null)
            for (int index = 0; index < items.Count; index++)
                if (StringComparer.OrdinalIgnoreCase.Equals(items[index].FullPath, selectedPath))
                {
                    selection = index;
                    break;
                }
        hover = -1;
        Redraw();
    }

    private int CategoryCount => categoryFilters && !collapsed && !iconsOnly ? CategoryNames.Length : 0;
    private float CategoryTop => TabStrip().HasValue ? FenceTabStrip.Bottom : FenceTokens.Header;

    [DllImport("user32", ExactSpelling = true)] private static extern nint CreatePopupMenu();
    [DllImport("user32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(nint menu, uint flags, nuint item, string text);
    [DllImport("user32", ExactSpelling = true)] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32", ExactSpelling = true)]
    private static extern uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint owner, nint rect);
    [DllImport("user32", ExactSpelling = true)] private static extern bool DestroyMenu(nint menu);
}
