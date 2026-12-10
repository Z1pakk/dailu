namespace HabitUser.Domain.ValueObjects;

/// <summary>One activity a sync brought in, kept on its log so the user can see what was synced.</summary>
/// <param name="ExternalId">Provider id; habit entries created from the activity carry the same one.</param>
public sealed record IntegrationSyncActivity(
    string ExternalId,
    DateTime OccurredAtUtc,
    string? Type,
    string? Notes,
    int Value
);
