using AiCoach.Application.Insights;
using AiCoach.Application.IntegratedServices;
using AiCoach.Domain.Enums;
using StrictId;

namespace AiCoach.UnitTests.Insights;

public class InsightFactsBuilderTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);

    private static readonly InsightPeriodRange Week = InsightPeriodRange.From(
        InsightPeriod.Weekly,
        Monday
    );

    private static CoachHabit Habit(string name = "Read") =>
        new(
            Id.NewId(),
            name,
            "Binary",
            0,
            "",
            "Daily",
            1,
            [],
            "Ongoing",
            false,
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        );

    // one entry a day from Monday on, with these values
    private static CoachEntryStats Stats(CoachHabit habit, params long[] dayTotals) =>
        new(
            habit.Id,
            dayTotals.Length,
            dayTotals.Length,
            dayTotals.Sum(),
            dayTotals.Select((_, i) => Monday.AddDays(i).DayOfWeek).ToDictionary(d => d, _ => 1),
            null,
            null,
            dayTotals
        );

    [Fact]
    public void Build_When_Daily_Should_CountPlannedAndDone()
    {
        var habit = Habit();

        var facts = InsightFactsBuilder.Build(
            Week,
            [habit],
            [Stats(habit, 1, 1, 1, 1, 1)],
            [Stats(habit, 1, 1)]
        );

        var fact = Assert.Single(facts.Habits);
        Assert.Equal((7, 5, 2), (fact.Planned, fact.Done, fact.DoneBefore));
    }

    [Fact]
    public void Build_Should_NameBestDayOnlyWhenOneDayWins()
    {
        var habit = Habit();
        var tie = Stats(habit, 1, 1);
        var winner = tie with
        {
            EntriesByWeekday = new Dictionary<DayOfWeek, int>
            {
                [DayOfWeek.Monday] = 1,
                [DayOfWeek.Tuesday] = 2,
            },
        };

        var tied = InsightFactsBuilder.Build(Week, [habit], [tie], []);
        var won = InsightFactsBuilder.Build(Week, [habit], [winner], []);

        Assert.Null(Assert.Single(tied.Habits).BestDay);
        Assert.Equal(DayOfWeek.Tuesday, Assert.Single(won.Habits).BestDay);
    }

    [Fact]
    public void Build_When_WeekDaysSet_Should_PlanThoseDays()
    {
        var habit = Habit() with
        {
            Frequency = "Weekly",
            WeekDays = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
        };

        var facts = InsightFactsBuilder.Build(Week, [habit], [Stats(habit, 1)], []);

        Assert.Equal(3, Assert.Single(facts.Habits).Planned);
    }

    [Fact]
    public void Build_When_Measurable_Should_CountOnlyDaysThatReachTarget()
    {
        var habit = Habit() with { Type = "Measurable", TargetValue = 10 };

        var facts = InsightFactsBuilder.Build(Week, [habit], [Stats(habit, 10, 4, 12)], []);

        Assert.Equal(2, Assert.Single(facts.Habits).Done);
    }

    [Fact]
    public void Build_When_CreatedMidWeek_Should_PlanOnlyDaysSince()
    {
        var friday = Monday.AddDays(4).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var habit = Habit() with { CreatedAtUtc = friday };

        var facts = InsightFactsBuilder.Build(Week, [habit], [Stats(habit, 1)], []);

        Assert.Equal(3, Assert.Single(facts.Habits).Planned);
    }

    [Fact]
    public void Build_Should_SkipArchivedAndLaterHabits()
    {
        var habit = Habit();
        var archived = Habit() with { IsArchived = true };
        var later = Habit() with
        {
            CreatedAtUtc = Monday.AddDays(7).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        };

        var facts = InsightFactsBuilder.Build(
            Week,
            [archived, later, habit],
            [Stats(habit, 1), Stats(archived, 1)],
            []
        );

        Assert.Equal(habit.Id, Assert.Single(facts.Habits).HabitId);
    }

    [Fact]
    public void Build_When_NothingLogged_Should_ReturnNoHabits()
    {
        var habit = Habit();

        var facts = InsightFactsBuilder.Build(Week, [habit], [], [Stats(habit, 1)]);

        Assert.Empty(facts.Habits);
    }

    [Fact]
    public void Build_Should_PutMostMissedFirst()
    {
        var good = Habit("Good");
        var missed = Habit("Missed");

        var facts = InsightFactsBuilder.Build(
            Week,
            [good, missed],
            [Stats(good, 1, 1, 1, 1, 1, 1), Stats(missed, 1)],
            []
        );

        Assert.Equal(["Missed", "Good"], facts.Habits.Select(h => h.Name));
    }

    [Fact]
    public void Build_Should_KeepEveryHabit()
    {
        var habits = Enumerable.Range(1, 30).Select(i => Habit($"Habit {i}")).ToList();

        var facts = InsightFactsBuilder.Build(Week, habits, [Stats(habits[0], 1)], []);

        Assert.Equal(30, facts.Habits.Count);
        Assert.Equal((30, 210), (facts.Totals().Habits, facts.Totals().Planned));
    }

    [Fact]
    public void Build_Should_ListLoggedDays()
    {
        var habit = Habit();

        var facts = InsightFactsBuilder.Build(Week, [habit], [Stats(habit, 1, 1)], []);

        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Tuesday], Assert.Single(facts.Habits).LoggedDays);
    }

    [Fact]
    public void Build_When_BelowTarget_Should_KeepWhatWasLogged()
    {
        var habit = Habit() with { Type = "Measurable", TargetValue = 10, TargetUnit = "km" };

        var facts = InsightFactsBuilder.Build(Week, [habit], [Stats(habit, 4, 9)], []);

        var fact = Assert.Single(facts.Habits);
        Assert.Equal((0, 2), (fact.Done, fact.LoggedDays.Count));
        Assert.Equal((10, "km", 13L, 9L), (fact.Target, fact.Unit, fact.Total, fact.HighestDay));
    }
}
