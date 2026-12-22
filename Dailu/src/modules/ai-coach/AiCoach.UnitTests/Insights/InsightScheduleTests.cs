using AiCoach.Application.Insights;
using AiCoach.Domain.Enums;

namespace AiCoach.UnitTests.Insights;

public class InsightScheduleTests
{
    [Theory]
    [InlineData(21, 0, false)] // Monday, the week has just ended
    [InlineData(21, 5, false)]
    [InlineData(21, 6, true)]
    [InlineData(24, 12, true)] // Thursday: catches up after an outage
    [InlineData(27, 23, true)] // Sunday
    [InlineData(28, 0, false)] // next Monday: now about the new week
    public void IsDue_When_Weekly_Should_StartMondayAtSixUtc(int day, int hour, bool expected)
    {
        var now = new DateTime(2026, 12, day, hour, 0, 0, DateTimeKind.Utc);
        var range = InsightPeriodRange.LastFinished(
            InsightPeriod.Weekly,
            DateOnly.FromDateTime(now)
        );

        Assert.Equal(expected, InsightSchedule.IsDue(range, now));
    }
}
