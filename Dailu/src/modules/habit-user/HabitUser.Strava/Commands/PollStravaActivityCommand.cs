using Dailu.Events.IntegrationEvents;
using HabitUser.Application.Features.Integration.SyncLogs;
using HabitUser.Application.Persistence;
using HabitUser.Domain.Entities;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using HabitUser.Strava.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;

namespace HabitUser.Strava.Commands;

/// <summary>Background sync of the current user's Strava integration. Has no cooldown.</summary>
public sealed record PollStravaActivityCommand : ICommand<Result>;

public sealed class PollStravaActivityCommandHandler(
    IHabitUserDbContext dbContext,
    ICurrentUserService currentUserService,
    IStravaActivityService stravaActivityService,
    TimeProvider timeProvider,
    ILogger<PollStravaActivityCommandHandler> logger
) : ICommandHandler<PollStravaActivityCommand, Result>
{
    public async ValueTask<Result> Handle(
        PollStravaActivityCommand request,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUserService.UserId;

        var entity = await dbContext
            .IntegrationConfigs.Include(x => x.HabitUser)
            .FirstOrDefaultAsync(
                c =>
                    c.HabitUser.IdentityUserId == userId
                    && c.Provider == IntegrationProvider.Strava,
                cancellationToken
            );

        if (entity?.Config is not StravaIntegrationConfig stravaConfig)
        {
            return Result.NotFound("Strava integration not found.");
        }

        var startedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        IReadOnlyList<IntegrationActivityItem> activities = [];
        string? errorMessage;

        try
        {
            var stravaResult = await stravaActivityService.PollAndSendAsync(
                userId,
                stravaConfig,
                entity.LastSyncedAtUtc,
                cancellationToken
            );

            if (stravaResult.RefreshedConfig is not null)
            {
                entity.Config = stravaResult.RefreshedConfig;
            }

            activities = stravaResult.Activities ?? [];
            errorMessage = stravaResult.Result.IsFailure ? stravaResult.Result.Error : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Strava polling failed for config {ConfigId}", entity.Id);
            errorMessage = "Unexpected error while syncing Strava.";
        }

        var finishedAtUtc = timeProvider.GetUtcNow().UtcDateTime;

        dbContext.AddSyncLog(
            entity,
            startedAtUtc,
            finishedAtUtc,
            entity.LastSyncedAtUtc,
            activities,
            errorMessage
        );

        if (errorMessage is null)
        {
            entity.LastSyncedAtUtc = finishedAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
