using SharedKernel.Helpers;

namespace Habit.UnitTests.SharedKernel;

public sealed class DateHelperTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 11, 56, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-60)] // an hour ago
    [InlineData(0)] // exactly now
    [InlineData(3)] // browser clock a few seconds ahead of the server
    [InlineData(300)] // right at the allowance
    public void IsInFuture_PastNowOrWithinAllowance_IsFalse(int secondsAhead)
    {
        DateHelper.IsInFuture(Now.AddSeconds(secondsAhead), Now).ShouldBeFalse();
    }

    [Theory]
    [InlineData(301)]
    [InlineData(3600)]
    [InlineData(86400)]
    public void IsInFuture_PastTheAllowance_IsTrue(int secondsAhead)
    {
        DateHelper.IsInFuture(Now.AddSeconds(secondsAhead), Now).ShouldBeTrue();
    }
}
