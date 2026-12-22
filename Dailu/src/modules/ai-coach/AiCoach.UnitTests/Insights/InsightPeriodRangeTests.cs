using AiCoach.Application.Insights;
using AiCoach.Domain.Enums;

namespace AiCoach.UnitTests.Insights;

public class InsightPeriodRangeTests
{
    [Theory]
    [InlineData(21)] // Monday
    [InlineData(23)] // Wednesday
    [InlineData(27)] // Sunday
    public void LastFinished_When_Weekly_Should_ReturnPreviousMondayToSunday(int day)
    {
        var range = InsightPeriodRange.LastFinished(
            InsightPeriod.Weekly,
            new DateOnly(2026, 12, day)
        );

        Assert.Equal(new DateOnly(2026, 12, 14), range.Start);
        Assert.Equal(new DateOnly(2026, 12, 21), range.End);
    }

    [Fact]
    public void Previous_Should_EndWhereThisOneStarts()
    {
        var range = InsightPeriodRange.From(InsightPeriod.Weekly, new DateOnly(2026, 12, 14));

        Assert.Equal(new DateOnly(2026, 12, 7), range.Previous().Start);
        Assert.Equal(range.Start, range.Previous().End);
    }
}
