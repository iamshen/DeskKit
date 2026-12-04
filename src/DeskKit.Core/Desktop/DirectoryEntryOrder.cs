namespace DeskKit.Core.Desktop;

public enum FenceSort { Name, Time, Type, Size, Manual }

public static class DirectoryEntryOrder
{
    public static IEnumerable<DirectoryEntry> Sort(IEnumerable<DirectoryEntry> items, FenceSort sort, bool descending,
        IReadOnlyList<string>? manualOrder = null)
    {
        var text = StringComparer.OrdinalIgnoreCase;
        var ordered = sort switch
        {
            FenceSort.Manual => OrderManually(items, manualOrder ?? []),
            FenceSort.Size => Order(items, item => item.Length, Comparer<long>.Default, descending),
            FenceSort.Time => Order(items, item => item.LastWriteTimeUtc, Comparer<DateTime>.Default, descending),
            FenceSort.Type => Order(items, item => item.IsDirectory ? string.Empty : Path.GetExtension(item.Name), text, descending),
            _ => Order(items, item => item.Name, text, descending)
        };
        return ordered.ThenBy(item => item.Name, text).ThenBy(item => item.FullPath, StringComparer.Ordinal);
    }

    private static IOrderedEnumerable<DirectoryEntry> OrderManually(IEnumerable<DirectoryEntry> items, IReadOnlyList<string> order)
    {
        var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < order.Count; index++)
            positions.TryAdd(order[index], index);
        return items.OrderBy(item => positions.GetValueOrDefault(item.FullPath, int.MaxValue));
    }

    private static IOrderedEnumerable<DirectoryEntry> Order<TKey>(IEnumerable<DirectoryEntry> items,
        Func<DirectoryEntry, TKey> selector, IComparer<TKey> comparer, bool descending) =>
        descending ? items.OrderByDescending(selector, comparer) : items.OrderBy(selector, comparer);
}
