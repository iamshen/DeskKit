using DeskKit.Core.Layouts;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class FencePositionTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("deskkit-fence-position-");

    [Fact]
    public void TransfersFenceAcrossDisplaysAndKeepsOneOwnerAcrossResolutions()
    {
        var source = new LayoutDisplay("Primary", 1920, 1080, 1, new(0, 0, 1920, 1040), true);
        var destination = new LayoutDisplay("Secondary", 2560, 1440, 1.5, new(0, 0, 1706, 930));
        var alternative = destination with { Width = 1920, Height = 1080, WorkArea = new(0, 0, 1280, 680) };
        var store = LayoutStore.Load(root.FullName);
        var folder = root.CreateSubdirectory("mapping");
        var moving = store.AddFence(source, new(80, 48, 360, 320), "Mapped", folder.FullName);
        var remaining = store.AddFence(source, new(100, 140, 360, 320), "Stays on primary");
        var existing = store.AddFence(alternative, new(10, 20, 240, 360), "Stays on secondary");
        var targetBounds = new LayoutRect(20, 40, 360, 320);

        Assert.True(store.PlaceFence(source, destination, moving.Id, targetBounds));
        Assert.True(store.SetFenceLocked(destination, moving.Id, true));
        store.Save();

        var reloaded = LayoutStore.Load(root.FullName);
        foreach (var chosen in new[] { destination, alternative })
        {
            var fences = reloaded.Resolve([source, chosen]);
            var moved = Assert.Single(fences, resolved => resolved.Fence.Id == moving.Id);
            Assert.Equal(chosen, moved.Display);
            Assert.Equal(targetBounds, moved.Fence.Bounds);
            Assert.True(moved.Fence.IsLocked);
            Assert.Equal(folder.FullName, Assert.Single(moved.Fence.Tabs).TargetPath);
            Assert.Contains(fences, resolved => resolved.Fence.Id == remaining.Id && resolved.Display == source);
            Assert.Contains(fences, resolved => resolved.Fence.Id == existing.Id && resolved.Display == chosen);
        }
    }

    public void Dispose() => root.Delete(recursive: true);
}
