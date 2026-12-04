using DeskKit.Core.Layouts;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class FenceRollupLayoutTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("deskkit-rollup-layout-");

    [Fact]
    public void PersistsOnlyTheSelectedFenceAndPreservesItsExpandedBounds()
    {
        var display = new LayoutDisplay("primary", 1920, 1080, 1, new(0, 0, 1920, 1040));
        var alternate = display with { Width = 1600, Height = 900, WorkArea = new(0, 0, 1600, 860) };
        var store = LayoutStore.Load(root.FullName);
        var bounds = new LayoutRect(40, 80, 320, 450);
        var fence = store.AddFence(display, bounds, "Folded");
        var sibling = store.AddFence(alternate, bounds, "Unchanged");

        Assert.True(store.SetFenceRollup(display, fence.Id, collapsed: true, autoCollapse: true, edgeAutoHide: true));
        Assert.True(store.SetFenceRollup(display, fence.Id, collapseDelayMs: 250));
        store.Save();

        foreach (var chosen in new[] { display, alternate })
        {
            var resolved = LayoutStore.Load(root.FullName).Resolve([chosen]);
            var saved = Assert.Single(resolved, item => item.Fence.Id == fence.Id).Fence;
            Assert.True(saved.IsCollapsed);
            Assert.True(saved.AutoCollapse);
            Assert.True(saved.EdgeAutoHide);
            Assert.Equal(250, saved.CollapseDelayMs);
            Assert.Equal(bounds, saved.Bounds);

            var unchanged = Assert.Single(resolved, item => item.Fence.Id == sibling.Id).Fence;
            Assert.False(unchanged.IsCollapsed);
            Assert.False(unchanged.AutoCollapse);
            Assert.False(unchanged.EdgeAutoHide);
            Assert.Equal(FencePlacement.DefaultCollapseDelayMs, unchanged.CollapseDelayMs);
        }
    }

    public void Dispose() => root.Delete(recursive: true);
}
