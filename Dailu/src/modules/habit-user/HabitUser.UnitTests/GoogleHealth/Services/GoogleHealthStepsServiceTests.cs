using Dailu.Events.IntegrationEvents;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using HabitUser.GoogleHealth.Models;
using HabitUser.GoogleHealth.Services;
using HabitUser.UnitTests.GoogleHealth.Fakes;
using SharedKernel.ResultPattern;

namespace HabitUser.UnitTests.GoogleHealth.Services;

public sealed class GoogleHealthStepsServiceTests
{
    private static readonly Guid UserId = StepsPoll.UserId;
    private static readonly DateOnly Today = new(2026, 12, 22);
    private static readonly DateOnly Yesterday = Today.AddDays(-1);

    private static readonly GoogleHealthIntegrationConfig Config = StepsPoll.Config;

    // ---- OccurredAtUtc: never in the future, past days stay at noon UTC ----

    [Theory]
    [InlineData(0, 5)] // just after midnight UTC
    [InlineData(6, 30)] // morning in Europe (UTC+2 = 08:30)
    [InlineData(11, 59)] // a minute before noon
    public void Poll_TodayBeforeNoonUtc_StampsNow(int hour, int minute)
    {
        var now = At(Today, hour, minute);

        var sent = Poll(now, Steps(Today, 4200));

        sent.Single().OccurredAtUtc.ShouldBe(now);
    }

    [Fact]
    public void Poll_TodayExactlyAtNoonUtc_StampsNoon()
    {
        var now = At(Today, 12, 0);

        var sent = Poll(now, Steps(Today, 4200));

        sent.Single().OccurredAtUtc.ShouldBe(At(Today, 12, 0));
    }

    [Theory]
    [InlineData(12, 1)]
    [InlineData(18, 0)]
    [InlineData(23, 59)]
    public void Poll_TodayAfterNoonUtc_StampsNoon(int hour, int minute)
    {
        var sent = Poll(At(Today, hour, minute), Steps(Today, 9000));

        sent.Single().OccurredAtUtc.ShouldBe(At(Today, 12, 0));
    }

    [Fact]
    public void Poll_YesterdayJustAfterMidnight_KeepsYesterdayNoon()
    {
        // The drift bug: yesterday's total must not move to today.
        var sent = Poll(At(Today, 0, 1), Steps(Yesterday, 11000));

        sent.Single().OccurredAtUtc.ShouldBe(At(Yesterday, 12, 0));
    }

    [Fact]
    public void Poll_YesterdayAndToday_StampsEachOnItsOwnDay()
    {
        var now = At(Today, 7, 15);

        var sent = Poll(now, Steps(Yesterday, 11000), Steps(Today, 1500));

        sent.Single(a => a.Value == 11000).OccurredAtUtc.ShouldBe(At(Yesterday, 12, 0));
        sent.Single(a => a.Value == 1500).OccurredAtUtc.ShouldBe(now);
    }

    [Fact]
    public void Poll_CivilDateAheadOfUtc_StampsNow()
    {
        // A user east of UTC is already on the 23rd while UTC is still the 22nd.
        var now = At(Today, 23, 30);

        var sent = Poll(now, Steps(Today.AddDays(1), 300));

        sent.Single().OccurredAtUtc.ShouldBe(now);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    [InlineData(12, 0)]
    [InlineData(23, 59)]
    public void Poll_AnyTime_NeverStampsTheFuture(int hour, int minute)
    {
        var now = At(Today, hour, minute);

        var sent = Poll(now, Steps(Yesterday, 8000), Steps(Today, 2000), Steps(Today.AddDays(1), 10));

        sent.ShouldAllBe(a => a.OccurredAtUtc <= now);
    }

    [Fact]
    public void Poll_StampsAreUtc()
    {
        var sent = Poll(At(Today, 8, 0), Steps(Yesterday, 8000), Steps(Today, 2000));

        sent.ShouldAllBe(a => a.OccurredAtUtc.Kind == DateTimeKind.Utc);
    }

    // ---- What gets sent and reported ----

    [Fact]
    public void Poll_SameDay_UsesOneExternalIdPerDay()
    {
        var first = Poll(At(Today, 8, 0), Steps(Today, 1000)).Single();
        var second = Poll(At(Today, 15, 0), Steps(Today, 6000)).Single();

        second.ExternalId.ShouldBe(first.ExternalId);
        Poll(At(Today, 8, 0), Steps(Yesterday, 1000)).Single().ExternalId.ShouldNotBe(first.ExternalId);
    }

    [Fact]
    public async Task Poll_PartialTotal_IsSentAndReportedAsNewActivity()
    {
        var dispatcher = new RecordingEventDispatcher();
        var service = Service(At(Today, 8, 0), dispatcher, Steps(Today, 4200));

        var result = await service.PollAndSendAsync(UserId, Config, null, CancellationToken.None);

        result.Result.IsSuccess.ShouldBeTrue();
        dispatcher.Activities.Single().Value.ShouldBe(4200);
        result.Activities.ShouldNotBeNull().Single().Value.ShouldBe(4200);
        result.RefreshedConfig.ShouldNotBeNull().LastSteps.ShouldBe(new GoogleHealthStepsSnapshot(Today, 4200));
    }

    [Fact]
    public async Task Poll_UnchangedTotal_IsSentButNotReportedAsNew()
    {
        var dispatcher = new RecordingEventDispatcher();
        var config = Config with { LastSteps = new GoogleHealthStepsSnapshot(Today, 4200) };
        var service = Service(At(Today, 9, 0), dispatcher, Steps(Today, 4200));

        var result = await service.PollAndSendAsync(UserId, config, null, CancellationToken.None);

        result.Result.IsSuccess.ShouldBeTrue();
        dispatcher.Activities.Count.ShouldBe(1);
        result.Activities.ShouldBeNull();
    }

    [Fact]
    public async Task Poll_NoSteps_SendsNothing()
    {
        var dispatcher = new RecordingEventDispatcher();
        var service = Service(At(Today, 9, 0), dispatcher);

        var result = await service.PollAndSendAsync(UserId, Config, null, CancellationToken.None);

        result.Result.IsSuccess.ShouldBeTrue();
        dispatcher.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Poll_ApiFails_ReturnsFailureAndSendsNothing()
    {
        var dispatcher = new RecordingEventDispatcher();
        var service = StepsPoll.Service(
            At(Today, 9, 0),
            dispatcher,
            Result<GoogleHealthStepsApiResult>.Failure("boom")
        );

        var result = await service.PollAndSendAsync(UserId, Config, null, CancellationToken.None);

        result.Result.IsFailure.ShouldBeTrue();
        dispatcher.Events.ShouldBeEmpty();
    }

    // ---- Helpers ----

    private static DateTime At(DateOnly day, int hour, int minute) =>
        day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc);

    private static GoogleHealthStepsModel Steps(DateOnly day, long count) => new(day, count);

    private static IReadOnlyList<IntegrationActivityItem> Poll(
        DateTime now,
        params GoogleHealthStepsModel[] steps
    ) => StepsPoll.Run(now, steps);

    private static GoogleHealthStepsService Service(
        DateTime now,
        RecordingEventDispatcher dispatcher,
        params GoogleHealthStepsModel[] steps
    ) => StepsPoll.Service(now, dispatcher, steps);
}
