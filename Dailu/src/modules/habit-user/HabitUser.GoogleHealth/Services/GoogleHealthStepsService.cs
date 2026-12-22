using Dailu.Events;
using Dailu.Events.IntegrationEvents;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using HabitUser.GoogleHealth.Models;
using Mediator;
using Microsoft.Extensions.Logging;
using SharedKernel.Event;
using SharedKernel.Helpers;
using SharedKernel.ResultPattern;

namespace HabitUser.GoogleHealth.Services;

public interface IGoogleHealthStepsService
{
    Task<GoogleHealthPollResult> PollAndSendAsync(
        Guid identityUserId,
        GoogleHealthIntegrationConfig config,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken
    );
}

public sealed class GoogleHealthStepsService(
    IGoogleHealthHttpClient googleHealthApiClient,
    IEventDispatcher eventDispatcher,
    TimeProvider timeProvider,
    ILogger<GoogleHealthStepsService> logger
) : IGoogleHealthStepsService
{
    public async Task<GoogleHealthPollResult> PollAndSendAsync(
        Guid identityUserId,
        GoogleHealthIntegrationConfig config,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken
    )
    {
        var after = lastSyncedAtUtc ?? timeProvider.GetUtcNow().UtcDateTime.Date;

        var stepsResult = await googleHealthApiClient.GetStepsAsync(
            config,
            after,
            cancellationToken
        );

        if (stepsResult.IsFailure)
        {
            logger.LogError(
                "Failed to fetch Google Health steps for user {UserId}: {Error}",
                identityUserId,
                stepsResult.Error
            );
            return new GoogleHealthPollResult(
                Result.Failure("Failed to fetch Google Health steps.")
            );
        }

        var steps = stepsResult
            .Value.Steps.Select(s => new IntegrationActivityItem(
                ExternalId: BuildStepsExternalId(identityUserId, s.Date),
                // Google's daily rollup only reports a civil date, not a time. Stamping the poll
                // time moved yesterday's total to today when a poll ran after midnight.
                OccurredAtUtc: OccurredAt(s.Date),
                Notes: null,
                Value: (int)Math.Min(s.StepCount, int.MaxValue),
                Source: new IntegrationActivitySourceDetails("Steps")
            ))
            .ToList();

        if (steps.Count == 0)
        {
            return new GoogleHealthPollResult(Result.Success(), stepsResult.Value.RefreshedConfig);
        }

        await eventDispatcher.SendAsync(
            new IntegrationActivitiesDetectedIntegrationEvent(
                identityUserId,
                IntegrationActivitySource.GoogleHealth,
                steps
            ),
            cancellationToken
        );

        // Every total is sent above, so a habit created mid-day still gets today's steps, but only
        // the ones that moved since the last sync count as new activity.
        var changedIds = stepsResult
            .Value.Steps.Where(s => IsChanged(s, config.LastSteps))
            .Select(s => BuildStepsExternalId(identityUserId, s.Date))
            .ToHashSet();
        if (changedIds.Count == 0)
        {
            return new GoogleHealthPollResult(Result.Success(), stepsResult.Value.RefreshedConfig);
        }

        var latest = stepsResult.Value.Steps.MaxBy(s => s.Date)!;
        var updatedConfig = (stepsResult.Value.RefreshedConfig ?? config) with
        {
            LastSteps = new GoogleHealthStepsSnapshot(latest.Date, latest.StepCount),
        };

        return new GoogleHealthPollResult(
            Result.Success(),
            updatedConfig,
            steps.Where(s => changedIds.Contains(s.ExternalId)).ToList()
        );
    }

    // Noon UTC keeps a past day's total on its own day. For today, noon UTC can still be ahead
    // of now (any poll before 12:00 UTC), and entries can't be in the future, so the
    // partial total was dropped; cap it at now.
    private DateTime OccurredAt(DateOnly date)
    {
        var noon = DateHelper.ToNoonUtc(date);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (noon > now)
        {
            return now;
        }

        return noon;
    }

    private static bool IsChanged(GoogleHealthStepsModel steps, GoogleHealthStepsSnapshot? last)
    {
        if (last is null || steps.Date > last.Date)
        {
            return steps.StepCount > 0;
        }

        return steps.Date == last.Date && steps.StepCount != last.StepCount;
    }

    // Deterministic per user+day so repeated polls of the same (still accumulating) day update
    // the same habit entry instead of creating a new one every time.
    private static string BuildStepsExternalId(Guid identityUserId, DateOnly date) =>
        $"google-health-steps-{identityUserId:N}-{date:yyyy-MM-dd}";
}
