using DeskKit.Core.Engine;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class DesktopClickPairTests
{
    [Fact]
    public void EachCompletedPairTogglesOnceIncludingAcrossTimerWrap()
    {
        var pair = new DesktopClickPair();
        Assert.False(pair.Press(true, 100, 100, uint.MaxValue - 2, 500, 4, 4));
        Assert.True(pair.Press(true, 102, 99, 2, 500, 4, 4));
        Assert.False(pair.Press(true, 100, 100, 3, 500, 4, 4));
        Assert.True(pair.Press(true, 100, 100, 4, 500, 4, 4));
    }

    [Fact]
    public void ForeignWindowOrExcessDistanceOrDelayBreaksThePair()
    {
        var pair = new DesktopClickPair();
        Assert.False(pair.Press(true, 20, 20, 10, 200, 4, 4));
        Assert.False(pair.Press(false, 20, 20, 20, 200, 4, 4));
        Assert.False(pair.Press(true, 20, 20, 30, 200, 4, 4));
        Assert.False(pair.Press(true, 23, 20, 40, 200, 4, 4));
        Assert.False(pair.Press(true, 23, 20, 241, 200, 4, 4));
    }
}
