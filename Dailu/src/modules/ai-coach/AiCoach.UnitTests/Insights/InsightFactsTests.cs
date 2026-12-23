using AiCoach.Application.Insights;
using AiCoach.Domain.Enums;
using AiCoach.Domain.ValueObjects;
using StrictId;

namespace AiCoach.UnitTests.Insights;

public class InsightFactsTests
{
    private static HabitFact Habit(int planned, int done, int doneBefore) =>
        new(Id.NewId(), "Read", planned, done, doneBefore, null, []);

    private static InsightFacts Facts(params HabitFact[] habits) =>
        new(InsightPeriodRange.From(InsightPeriod.Weekly, new DateOnly(2026, 12, 14)), habits);

    [Fact]
    public void Totals_Should_CountAcrossHabits()
    {
        var totals = Facts(Habit(7, 7, 5), Habit(3, 1, 2), Habit(5, 2, 2)).Totals();

        Assert.Equal(new InsightTotals(3, 15, 10, 1, 1, 1), totals);
    }

    [Fact]
    public void Totals_When_MoreDoneThanPlanned_Should_CapPerHabit()
    {
        var totals = Facts(Habit(3, 6, 6), Habit(3, 0, 0)).Totals();

        Assert.Equal((6, 3), (totals.Planned, totals.Done));
    }

    [Fact]
    public void Totals_Should_SkipHabitsWithoutPlan()
    {
        var totals = Facts(Habit(0, 4, 0), Habit(7, 5, 5)).Totals();

        Assert.Equal(new InsightTotals(1, 7, 5, 0, 0, 0), totals);
    }

    [Fact]
    public void RenderFacts_Should_IncludeTotalsAndEveryHabit()
    {
        var habits = Enumerable.Range(0, 12).Select(_ => Habit(7, 3, 2)).ToArray();

        var text = InsightPrompt.RenderFacts(Facts(habits));

        Assert.Contains("All habits: 12 with a plan, done 36 of 84 planned days", text);
        Assert.All(habits, h => Assert.Contains(h.HabitId.ToString(), text));
    }
}
