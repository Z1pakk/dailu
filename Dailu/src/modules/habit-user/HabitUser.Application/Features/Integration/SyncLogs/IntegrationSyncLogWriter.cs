using HabitUser.Application.Persistence;
using Dailu.Events.IntegrationEvents;
using HabitUser.Domain.Entities;
using HabitUser.Domain.ValueObjects;
using StrictId;

namespace HabitUser.Application.Features.Integration.SyncLogs;

public static class IntegrationSyncLogWriter
{
    public static void AddSyncLog(
        this IHabitUserDbContext dbContext,
        IntegrationConfigEntity integration,
        DateTime startedAtUtc,
        DateTime finishedAtUtc,
        DateTime? syncedFromUtc,
        IReadOnlyList<IntegrationActivityItem> activities,
        string? errorMessage
    )
    {
        dbContext.IntegrationSyncLogs.Add(
            new IntegrationSyncLogEntity
            {
                Id = Id<IntegrationSyncLogEntity>.NewId(),
                HabitUserId = integration.HabitUserId,
                Provider = integration.Provider,
                IntegrationConfigId = integration.Id,
                StartedAtUtc = startedAtUtc,
                FinishedAtUtc = finishedAtUtc,
                SyncedFromUtc = syncedFromUtc,
                Status =
                    errorMessage is null
                        ? IntegrationSyncStatus.Success
                        : IntegrationSyncStatus.Failed,
                ActivitiesCount = activities.Count,
                Activities = activities
                    .Select(a => new IntegrationSyncActivity(
                        a.ExternalId,
                        a.OccurredAtUtc,
                        a.Source?.Type,
                        a.Notes,
                        a.Value
                    ))
                    .ToList(),
                ErrorMessage = Truncate(errorMessage),
            }
        );
    }

    public static void AddRemovedLog(
        this IHabitUserDbContext dbContext,
        IntegrationConfigEntity integration,
        DateTime removedAtUtc
    )
    {
        dbContext.IntegrationSyncLogs.Add(
            new IntegrationSyncLogEntity
            {
                Id = Id<IntegrationSyncLogEntity>.NewId(),
                HabitUserId = integration.HabitUserId,
                Provider = integration.Provider,
                StartedAtUtc = removedAtUtc,
                FinishedAtUtc = removedAtUtc,
                Status = IntegrationSyncStatus.Removed,
            }
        );
    }

    private static string? Truncate(string? value) =>
        value is { Length: > IntegrationSyncLogEntity.ErrorMessageMaxLength }
            ? value[..IntegrationSyncLogEntity.ErrorMessageMaxLength]
            : value;
}
