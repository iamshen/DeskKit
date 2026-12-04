using DeskKit.Core.Desktop;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class DirectoryEntryOrderTests
{
    [Theory]
    [InlineData(FenceSort.Name, false, "A.zip,B.md,c.png")]
    [InlineData(FenceSort.Name, true, "c.png,B.md,A.zip")]
    [InlineData(FenceSort.Size, false, "c.png,A.zip,B.md")]
    [InlineData(FenceSort.Size, true, "A.zip,B.md,c.png")]
    [InlineData(FenceSort.Type, false, "B.md,c.png,A.zip")]
    [InlineData(FenceSort.Time, true, "B.md,c.png,A.zip")]
    public void SortsAndBreaksTiesByName(FenceSort order, bool descending, string expected)
    {
        var files = new[]
        {
            Item("B.md", 9, 3), Item("c.png", 3, 2), Item("A.zip", 9, 1)
        };
        Assert.Equal(expected, string.Join(",", DirectoryEntryOrder.Sort(files, order, descending).Select(entry => entry.Name)));
    }

    [Fact]
    public void ManualSortKeepsKnownPathsAndAppendsNewNames()
    {
        var files = new[] { Item("D.txt", 1, 1), Item("c.txt", 1, 1), Item("A.txt", 1, 1), Item("B.txt", 1, 1) };
        var ordered = DirectoryEntryOrder.Sort(files, FenceSort.Manual, true, ["C.TXT", "gone.txt", "A.txt"]);
        Assert.Equal(["c.txt", "A.txt", "B.txt", "D.txt"], ordered.Select(item => item.Name));
    }

    private static DirectoryEntry Item(string name, long length, int day) =>
        new(name, name, FileAttributes.Normal) { Length = length, LastWriteTimeUtc = DateTime.UnixEpoch.AddDays(day) };
}
