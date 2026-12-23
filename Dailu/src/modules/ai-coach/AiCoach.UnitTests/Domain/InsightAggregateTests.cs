using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using AiCoach.Domain.ValueObjects;
using Dailu.Events.IntegrationEvents;
using StrictId;

namespace AiCoach.UnitTests.Domain;

public class InsightAggregateTests
{
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly DateTime Now = new(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc);

    private static readonly Dictionary<Id, string> NoTexts = [];

    private static InsightAggregate Pending() =>
        InsightAggregate.Request(Guid.NewGuid(), InsightPeriod.Weekly, Monday, Now).Value!;

    [Fact]
    public void Request_When_NotMonday_Should_Fail()
    {
        var result = InsightAggregate.Request(
            Guid.NewGuid(),
            InsightPeriod.Weekly,
            Monday.AddDays(1),
            Now
        );

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Request_When_NoPeriod_Should_Fail()
    {
        var result = InsightAggregate.Request(Guid.NewGuid(), InsightPeriod.None, Monday, Now);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Request_Should_BePendingAndRaiseEvent()
    {
        var entity = Pending().ToEntity();

        Assert.Equal(InsightStatus.Pending, entity.Status);
        Assert.Equal((InsightPeriod.Weekly, Monday), (entity.Period, entity.PeriodStart));
        var raised = Assert.IsType<InsightRequestedIntegrationEvent>(
            Assert.Single(entity.DomainEvents)
        );
        Assert.Equal(entity.Id.ToId(), raised.InsightId);
    }

    [Fact]
    public void Complete_Should_TrimAndCutLongText()
    {
        var insight = Pending();

        var result = insight.Complete("  Title ", new string('a', 700), null, [], NoTexts, Now);

        var entity = insight.ToEntity();
        Assert.True(result.IsSuccess);
        Assert.Equal(InsightStatus.Ready, entity.Status);
        Assert.Equal("Title", entity.Title);
        Assert.Equal(InsightAggregate.BodyMaxLength, entity.Body!.Length);
    }

    [Fact]
    public void Complete_Should_GiveHabitRowsOnce()
    {
        var insight = Pending();
        var habit = new HabitFact(
            Id.NewId(),
            "Read",
            7,
            4,
            6,
            null,
            [DayOfWeek.Monday],
            0,
            "",
            4,
            1
        );

        insight.Complete(
            "Title",
            "Body",
            null,
            [habit],
            new Dictionary<Id, string> { [habit.HabitId] = " " + new string('a', 500) },
            Now
        );

        var row = Assert.Single(insight.ConsumeNewHabits());
        Assert.Equal(insight.ToEntity().Id, row.InsightId);
        Assert.Equal(
            (habit.HabitId, "Read", 7, 4, 6),
            (row.HabitId, row.Name, row.Planned, row.Done, row.DoneBefore)
        );
        Assert.Equal([DayOfWeek.Monday], row.LoggedDays);
        Assert.Equal(InsightHabitEntity.TextMaxLength, row.Text!.Length);
        Assert.Empty(insight.ConsumeNewHabits());
    }

    [Fact]
    public void Complete_When_AlreadyReady_Should_Fail()
    {
        var insight = Pending();
        insight.Complete("First", "Body", null, [], NoTexts, Now);

        var result = insight.Complete("Second", "Body", null, [], NoTexts, Now);

        Assert.True(result.IsFailure);
        Assert.Equal("First", insight.ToEntity().Title);
    }

    [Fact]
    public void RetryIfDue_When_JustFailed_Should_Wait()
    {
        var insight = Pending();
        insight.Fail(Now);

        Assert.False(insight.RetryIfDue(Now.AddSeconds(3)));
        Assert.Equal(InsightStatus.Failed, insight.ToEntity().Status);
    }

    [Fact]
    public void RetryIfDue_When_DelayPassed_Should_RaiseEventAgain()
    {
        var insight = Pending();
        insight.ClearDomainEvents();
        insight.Fail(Now);

        Assert.True(insight.RetryIfDue(Now + InsightAggregate.RetryDelay));

        var entity = insight.ToEntity();
        Assert.Equal(InsightStatus.Pending, entity.Status);
        Assert.Single(entity.DomainEvents);
    }

    [Fact]
    public void RetryIfDue_When_PendingIsFresh_Should_DoNothing()
    {
        Assert.False(Pending().RetryIfDue(Now.AddMinutes(1)));
    }

    [Fact]
    public void RetryIfDue_When_PendingIsStuck_Should_CountAttemptAndStopAtMax()
    {
        var insight = Pending();
        var now = Now;
        for (var i = 0; i < InsightAggregate.MaxAttempts; i++)
        {
            now += InsightAggregate.PendingTimeout;
            Assert.True(insight.RetryIfDue(now));
        }

        var entity = insight.ToEntity();
        Assert.Equal(InsightStatus.Failed, entity.Status);
        Assert.Equal(InsightAggregate.MaxAttempts, entity.Attempts);
        Assert.False(insight.RetryIfDue(now.AddDays(1)));
    }
}
