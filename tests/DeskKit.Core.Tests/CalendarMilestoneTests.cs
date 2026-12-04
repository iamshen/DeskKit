using DeskKit.Core.Settings;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class CalendarMilestoneTests
{
    [Fact]
    public void CountdownRetainsDateWhenItHasPassed()
    {
        var target = new DateOnly(2026, 12, 4);
        var note = new CalendarMilestone("发布", target, false);
        Assert.Equal(target, note.Occurrence(target.AddDays(7)));
    }

    [Fact]
    public void AnniversaryKeepsFebruary29AndUsesLastDayInNonLeapYears()
    {
        var anniversary = new CalendarMilestone("纪念", new DateOnly(2024, 2, 29), true);
        Assert.Equal(new DateOnly(2026, 2, 28), anniversary.Occurrence(new DateOnly(2026, 2, 28)));
        Assert.Equal(new DateOnly(2027, 2, 28), anniversary.Occurrence(new DateOnly(2026, 3, 1)));
        Assert.Equal(new DateOnly(2028, 2, 29), anniversary.Occurrence(new DateOnly(2027, 3, 1)));
        Assert.False(CalendarMilestone.TryReadDate("2026-02-29", out _));
    }
}
