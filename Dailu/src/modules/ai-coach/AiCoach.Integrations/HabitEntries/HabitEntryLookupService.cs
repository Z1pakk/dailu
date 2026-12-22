using AiCoach.Application.IntegratedServices;
using HabitEntry.DataTransfer.Services;
using StrictId;

namespace AiCoach.Integrations.HabitEntries;

public sealed class HabitEntryLookupService(IHabitEntryDataTransferService entries)
    : IHabitEntryLookupService
{
    public async Task<IReadOnlyList<CoachEntry>> GetEntriesAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        int take,
        CancellationToken ct
    )
    {
        var rows = await entries.GetEntriesAsync(fromUtc, toUtc, habitId, take, ct);

        return rows.Select(e => new CoachEntry(
                e.HabitId,
                e.CompletedAtUtc,
                e.Value,
                e.Notes,
                e.Source
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<CoachEntryStats>> GetStatsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        CancellationToken ct
    )
    {
        var rows = await entries.GetStatsAsync(fromUtc, toUtc, habitId, ct);

        return rows.Select(s => new CoachEntryStats(
                s.HabitId,
                s.EntryCount,
                s.DaysWithEntries,
                s.TotalValue,
                s.EntriesByWeekday,
                s.FirstEntryUtc,
                s.LastEntryUtc,
                s.DayTotals
            ))
            .ToList();
    }

    public Task<IReadOnlyList<Guid>> GetActiveUserIdsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct
    ) => entries.GetActiveUserIdsAsync(fromUtc, toUtc, ct);
}
