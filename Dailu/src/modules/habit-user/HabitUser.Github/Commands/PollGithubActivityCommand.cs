using Dailu.Events.IntegrationEvents;
using HabitUser.Application.Features.Integration.SyncLogs;
using HabitUser.Application.Persistence;
using HabitUser.Domain.Entities;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using HabitUser.Github.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;

namespace HabitUser.Github.Commands;

/// <summary>Background sync of the current user's GitHub integration. Has no cooldown.</summary>
public sealed record PollGithubActivityCommand : ICommand<Result>;

public sealed class PollGithubActivityCommandHandler(
    IHabitUserDbContext dbContext,
    ICurrentUserService currentUserService,
    IGitHubActivityService githubActivityService,
    TimeProvider timeProvider,
    ILogger<PollGithubActivityCommandHandler> logger
) : ICommandHandler<PollGithubActivityCommand, Result>
{
    public async ValueTask<Result> Handle(
        PollGithubActivityCommand request,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUserService.UserId;

        var entity = await dbContext
            .IntegrationConfigs.Include(x => x.HabitUser)
            .FirstOrDefaultAsync(
                c =>
                    c.HabitUser.IdentityUserId == userId
                    && c.Provider == IntegrationProvider.Github,
                cancellationToken
            );

        if (entity?.Config is not GithubIntegrationConfig githubConfig)
        {
            return Result.NotFound("GitHub integration not found.");
        }

        var startedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        IReadOnlyList<IntegrationActivityItem> activities = [];
        string? errorMessage;

        try
        {
            var result = await githubActivityService.PollAndSendAsync(
                userId,
                githubConfig,
                entity.LastSyncedAtUtc,
                cancellationToken
            );

            activities = result.Activities ?? [];
            errorMessage = result.Result.IsFailure ? result.Result.Error : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "GitHub polling failed for config {ConfigId}", entity.Id);
            errorMessage = "Unexpected error while syncing GitHub.";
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
