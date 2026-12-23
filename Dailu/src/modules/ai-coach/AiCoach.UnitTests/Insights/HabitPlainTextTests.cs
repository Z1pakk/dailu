using AiCoach.Application.Insights;

namespace AiCoach.UnitTests.Insights;

public class HabitPlainTextTests
{
    [Theory]
    [InlineData(7, 0, 0, "Nothing was logged.")]
    [InlineData(0, 1, 1, "Logged on 1 day. It has no weekly plan.")]
    [InlineData(7, 0, 5, "Logged on 5 days, reached the target on 0.")]
    [InlineData(3, 3, 3, "Done on 3 days, planned 3.")]
    public void From_Should_DescribeTheNumbers(int planned, int done, int logged, string expected)
    {
        Assert.Equal(expected, HabitPlainText.From(planned, done, logged));
    }
}
