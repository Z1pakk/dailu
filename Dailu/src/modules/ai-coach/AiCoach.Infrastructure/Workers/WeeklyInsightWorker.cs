using AiCoach.Application.Features.GetLatestInsight;
using AiCoach.Application.Features.GetUsersDueForInsight;
using AiCoach.Domain.Enums;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedInfrastructure.User;

namespace AiCoach.Infrastructure.Workers;

/// <summary>
/// Requests last week's insight for every active user, from Monday 06:00 UTC. It checks every
/// hour instead of sleeping until Monday, so a restart or an outage only delays the run.
/// Users who already have their insight are skipped, so the other checks do nothing.
/// </summary>
public sealed partial class WeeklyInsightWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<WeeklyInsightWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    /// <summary>Spreads the AI calls: hosted providers limit requests per minute.</summary>
    private static readonly TimeSpan PauseBetweenUsers = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RequestDueInsightsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogRunFailed(ex);
            }

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }

    private async Task RequestDueInsightsAsync(CancellationToken ct)
    {
        var userIds = await GetDueUsersAsync(ct);
        if (userIds.Count == 0)
        {
            return;
        }

        LogRequesting(userIds.Count);

        foreach (var userId in userIds)
        {
            try
            {
                await RequestAsync(userId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // one user must not stop the others; the next check tries again
                LogUserFailed(ex, userId);
            }

            await Task.Delay(PauseBetweenUsers, ct);
        }
    }

    private async Task<IReadOnlyList<Guid>> GetDueUsersAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        return await sender.Send(new GetUsersDueForInsightQuery(InsightPeriod.Weekly), ct);
    }

    private async Task RequestAsync(Guid userId, CancellationToken ct)
    {
        // a scope per user: everything inside, the published event too, runs as that user
        await using var scope = scopeFactory.CreateUserScope(userId);

        // the same query the page sends: it creates the row, or retries a failed one
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new GetLatestInsightQuery(InsightPeriod.Weekly), ct);

        if (result.IsFailure)
        {
            LogNotRequested(userId, result.Error);
        }
    }

    [LoggerMessage(LogLevel.Information, "Requesting weekly insights for {UserCount} users")]
    partial void LogRequesting(int userCount);

    [LoggerMessage(LogLevel.Error, "Weekly insight run failed")]
    partial void LogRunFailed(Exception ex);

    [LoggerMessage(LogLevel.Error, "Requesting the weekly insight of user {UserId} failed")]
    partial void LogUserFailed(Exception ex, Guid userId);

    [LoggerMessage(LogLevel.Warning, "Weekly insight of user {UserId} not requested: {Error}")]
    partial void LogNotRequested(Guid userId, string error);
}
