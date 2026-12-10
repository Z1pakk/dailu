using System.Globalization;
using Dailu.Events;
using Dailu.Events.IntegrationEvents;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using HabitUser.Strava.Models;
using Mediator;
using Microsoft.Extensions.Logging;
using SharedKernel.Event;
using SharedKernel.ResultPattern;

namespace HabitUser.Strava.Services;

public sealed record StravaActivityPollResult(
    Result Result,
    StravaIntegrationConfig? RefreshedConfig = null,
    IReadOnlyList<IntegrationActivityItem>? Activities = null
);

public interface IStravaActivityService
{
    Task<StravaActivityPollResult> PollAndSendAsync(
        Guid identityUserId,
        StravaIntegrationConfig config,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken
    );
}

public sealed class StravaActivityService(
    IStravaHttpClient stravaApiClient,
    IEventDispatcher eventDispatcher,
    TimeProvider timeProvider,
    ILogger<StravaActivityService> logger
) : IStravaActivityService
{
    public async Task<StravaActivityPollResult> PollAndSendAsync(
        Guid identityUserId,
        StravaIntegrationConfig config,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken
    )
    {
        var after = lastSyncedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime.Date;

        var apiResult = await stravaApiClient.GetActivitiesAsync(config, after, cancellationToken);

        if (apiResult.IsFailure)
        {
            logger.LogError(
                "Failed to fetch Strava activities for user {UserId}: {Error}",
                identityUserId,
                apiResult.Error
            );
            return new StravaActivityPollResult(
                Result.Failure("Failed to fetch Strava activities.")
            );
        }

        var activities = apiResult
            .Value.Activities.Select(a => new IntegrationActivityItem(
                ExternalId: a.Id.ToString(CultureInfo.InvariantCulture),
                OccurredAtUtc: a.StartDateUtc,
                Notes: BuildNotes(a.Type, a.Name, a.Distance, a.Description),
                Value: CalculateValue(a.Distance),
                Source: new IntegrationActivitySourceDetails(a.Type)
            ))
            .ToList();

        if (activities.Count == 0)
        {
            return new StravaActivityPollResult(Result.Success(), apiResult.Value.RefreshedConfig);
        }

        await eventDispatcher.SendAsync(
            new IntegrationActivitiesDetectedIntegrationEvent(
                identityUserId,
                IntegrationActivitySource.Strava,
                activities
            ),
            cancellationToken
        );

        return new StravaActivityPollResult(
            Result.Success(),
            apiResult.Value.RefreshedConfig,
            activities
        );
    }

    private static string BuildNotes(string type, string name, float distance, string? description)
    {
        var distanceKm = distance > 0 ? $" ({distance / 1000:F1} km)" : string.Empty;
        var desc = !string.IsNullOrWhiteSpace(description) ? $" — {description}" : string.Empty;
        return $"[{type}] {name}{distanceKm}{desc}";
    }

    private static int CalculateValue(float distance)
    {
        return distance > 0 ? Math.Max(1, (int)Math.Round(distance / 10f)) : 1;
    }
}
