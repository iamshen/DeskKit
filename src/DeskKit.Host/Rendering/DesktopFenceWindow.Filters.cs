using DeskKit.Core.Rules;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    internal static readonly string[] CategoryNames = ["全部", "文档", "文件夹", "图片", "其他"];
    private IReadOnlyList<FenceItem> allItems = [];
    private int category;
    private string filterText = "";
    internal const float CategoryHeight = 28;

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
}
