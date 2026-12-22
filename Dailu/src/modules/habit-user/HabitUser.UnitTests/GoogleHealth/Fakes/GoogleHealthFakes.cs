using Dailu.Events.IntegrationEvents;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using HabitUser.GoogleHealth.Models;
using HabitUser.GoogleHealth.Services;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Event;
using SharedKernel.ResultPattern;

namespace HabitUser.UnitTests.GoogleHealth.Fakes;

internal sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
}

internal sealed class RecordingEventDispatcher : IEventDispatcher
{
    public List<IEvent> Events { get; } = [];

    public IReadOnlyList<IntegrationActivityItem> Activities =>
        Events
            .OfType<IntegrationActivitiesDetectedIntegrationEvent>()
            .SelectMany(e => e.Activities)
            .ToList();

    public Task SendAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : IEvent
    {
        Events.Add(@event);
        return Task.CompletedTask;
    }

    public Task SendAsync<T>(IReadOnlyList<T> events, CancellationToken cancellationToken = default)
        where T : IEvent
    {
        foreach (var e in events)
        {
            Events.Add(e);
        }
        return Task.CompletedTask;
    }
}

internal sealed class FakeGoogleHealthClient(Result<GoogleHealthStepsApiResult> steps)
    : IGoogleHealthHttpClient
{
    public Task<Result<GoogleHealthStepsApiResult>> GetStepsAsync(
        GoogleHealthIntegrationConfig config,
        DateTime? afterDateTimeUtc = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(steps);

    public Task<Result<GoogleHealthApiResult>> GetActivitiesAsync(
        GoogleHealthIntegrationConfig config,
        DateTime? afterDateTimeUtc = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<Result<GoogleHealthTokensModel>> ExchangeAuthorizationCodeAsync(
        string code,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<GoogleHealthUserProfileModel?> GetUserProfileAsync(
        string accessToken,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();
}

internal static class StepsPoll
{
    public static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    public static readonly GoogleHealthIntegrationConfig Config = new(
        "access",
        "refresh",
        new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    );

    public static GoogleHealthStepsService Service(
        DateTime utcNow,
        RecordingEventDispatcher dispatcher,
        params GoogleHealthStepsModel[] steps
    ) => Service(utcNow, dispatcher, Result<GoogleHealthStepsApiResult>.Success(new GoogleHealthStepsApiResult(steps)));

    public static GoogleHealthStepsService Service(
        DateTime utcNow,
        RecordingEventDispatcher dispatcher,
        Result<GoogleHealthStepsApiResult> apiResult
    ) =>
        new(
            new FakeGoogleHealthClient(apiResult),
            dispatcher,
            new FixedTimeProvider(utcNow),
            NullLogger<GoogleHealthStepsService>.Instance
        );

    /// <summary>Runs one poll at <paramref name="utcNow"/> and returns the activities it sent.</summary>
    public static IReadOnlyList<IntegrationActivityItem> Run(
        DateTime utcNow,
        params GoogleHealthStepsModel[] steps
    )
    {
        var dispatcher = new RecordingEventDispatcher();
        Service(utcNow, dispatcher, steps)
            .PollAndSendAsync(UserId, Config, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return dispatcher.Activities;
    }
}
