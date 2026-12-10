using HabitUser.Domain.Entities;
using HabitUser.Domain.ValueObjects;

namespace HabitUser.Application.Features.Integration.Models;

public sealed record IntegrationSyncLogModel(
    DateTime StartedAtUtc,
    DateTime FinishedAtUtc,
    IntegrationSyncStatus Status,
    int ActivitiesCount,
    string? ErrorMessage
)
{
    /// <summary>Filled by the sync log endpoint only, not for an integration's last sync.</summary>
    public IReadOnlyList<IntegrationSyncActivity> Activities { get; init; } = [];
}
