using HabitUser.Application.Features.Integration;
using HabitUser.Domain.Entities;
using HabitUser.Strava.Commands;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedInfrastructure.User;

namespace HabitUser.Strava.Workers;

public sealed class StravaActivityWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<StravaActivityWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollAllUsersAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Strava activity polling failed");
            }

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }

    private async Task PollAllUsersAsync(CancellationToken ct)
    {
        foreach (var userId in await GetUserIdsAsync(ct))
        {
            try
            {
                // a scope per user: saved rows and published events carry that user
                await using var scope = scopeFactory.CreateUserScope(userId);
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                await sender.Send(new PollStravaActivityCommand(), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // one user must not stop the others
                logger.LogError(ex, "Strava activity polling failed for user {UserId}", userId);
            }
        }
    }

    private async Task<IReadOnlyList<Guid>> GetUserIdsAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        return await sender.Send(new GetIntegrationUserIdsQuery(IntegrationProvider.Strava), ct);
    }
}
