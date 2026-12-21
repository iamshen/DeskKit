using DeskKit.Core.Layouts;
using Xunit;

namespace DeskKit.Core.Tests;

public class FencePlacementPolicyTests
{
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void RightAnchoredPlacementAvoidsWidgetAndExistingFences(double scale)
    {
        var work = new LayoutRect(31 / scale, 22 / scale, 1920 / scale, 1060 / scale);
        var calendar = new LayoutRect(work.X + work.Width - 300, work.Y, 300, 400);
        var existing = new List<LayoutRect> { calendar };
        var empty = FencePlacementPolicy.Find(work, []);
        Assert.Equal(work.X + work.Width, empty.X + empty.Width, 6);
        Assert.Equal(work.Y + 24, empty.Y, 6);
        for (int i = 0; i < 3; ++i)
        {
            var next = FencePlacementPolicy.Find(work, existing);
            Assert.InRange(next.X, work.X, work.X + work.Width);
            Assert.InRange(next.Y, work.Y, work.Y + work.Height);
            Assert.True(next.X + next.Width <= work.X + work.Width + .00001);
            Assert.True(next.Y + next.Height <= work.Y + work.Height + .00001);
            Assert.DoesNotContain(existing, old => Overlaps(old, next));
            existing.Add(next);
        }
        Assert.Equal(calendar, existing[0]);
    }

    [Fact]
    public void NarrowWorkAreaAndOccupiedSpaceShrink()
    {
        var work = new LayoutRect(10, 20, 205, 230);
        var occupied = new LayoutRect(100, 20, 115, 230);
        var next = FencePlacementPolicy.Find(work, [occupied]);
        Assert.Equal(new LayoutRect(10, 20, 86, 230), next);
        Assert.Throws<InvalidOperationException>(() => FencePlacementPolicy.Find(work, [work]));
    }

    [Fact]
    public void ExistingFenceStacksThenMovesLeft()
    {
        var work = new LayoutRect(0, 0, 1140, 900);
        var first = FencePlacementPolicy.Find(work, []);
        var second = FencePlacementPolicy.Find(work, [first]);
        var third = FencePlacementPolicy.Find(work, [first, second]);
        Assert.Equal(new LayoutRect(860, 24, 280, 418), first);
        Assert.Equal(new LayoutRect(860, 446, 280, 418), second);
        Assert.Equal(new LayoutRect(576, 24, 280, 418), third);
    }

    private static bool Overlaps(LayoutRect a, LayoutRect b) =>
        a.X < b.X + b.Width && a.X + a.Width > b.X &&
        a.Y < b.Y + b.Height && a.Y + a.Height > b.Y;
}
