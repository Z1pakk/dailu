using HabitUser.Domain.ValueObjects;

namespace HabitUser.Domain.Entities;

public class IntegrationSyncLogEntity : BaseEntity<Id<IntegrationSyncLogEntity>>
{
    public const int ErrorMessageMaxLength = 1000;

    public required Id<HabitUserEntity> HabitUserId { get; set; }

    public virtual HabitUserEntity HabitUser { get; set; } = null!;

    public required IntegrationProvider Provider { get; set; }

    /// <summary>Null once the integration is disconnected; the log outlives its config.</summary>
    public Id<IntegrationConfigEntity>? IntegrationConfigId { get; set; }

    public virtual IntegrationConfigEntity? IntegrationConfig { get; set; }

    public required DateTime StartedAtUtc { get; set; }

    public required DateTime FinishedAtUtc { get; set; }

    public required IntegrationSyncStatus Status { get; set; }

    public int ActivitiesCount { get; set; }

    /// <summary>Empty for logs written before activities were stored, even if the count isn't 0.</summary>
    public IReadOnlyList<IntegrationSyncActivity> Activities { get; set; } = [];

    public DateTime? SyncedFromUtc { get; set; }

    public string? ErrorMessage { get; set; }
}
