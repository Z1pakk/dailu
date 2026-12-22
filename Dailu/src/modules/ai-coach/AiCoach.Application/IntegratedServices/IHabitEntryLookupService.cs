using StrictId;

namespace AiCoach.Application.IntegratedServices;

public sealed record CoachEntry(
    Id HabitId,
    DateTime CompletedAtUtc,
    int Value,
    string? Notes,
    string Source // "Manual" | "Automation"
); // no entry id: no tool takes one, so it's only noise in the context window

public sealed record CoachEntryStats(
    Id HabitId,
    int EntryCount,
    int DaysWithEntries,
    long TotalValue,
    IReadOnlyDictionary<DayOfWeek, int> EntriesByWeekday,
    DateTime? FirstEntryUtc,
    DateTime? LastEntryUtc,
    IReadOnlyList<long> DayTotals // sum of entry values per day with entries
);

public interface IHabitEntryLookupService
{
    Task<IReadOnlyList<CoachEntry>> GetEntriesAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        int take,
        CancellationToken ct
    );

    Task<IReadOnlyList<CoachEntryStats>> GetStatsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        CancellationToken ct
    );

    /// <summary>Every user who logged something in the range. For background jobs only.</summary>
    Task<IReadOnlyList<Guid>> GetActiveUserIdsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct
    );
}
