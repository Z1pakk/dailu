using StrictId;

namespace HabitEntry.DataTransfer.Models;

public sealed record HabitEntryStatsModel(
    Id HabitId,
    int EntryCount,
    int DaysWithEntries,
    long TotalValue,
    IReadOnlyDictionary<DayOfWeek, int> EntriesByWeekday,
    DateTime? FirstEntryUtc,
    DateTime? LastEntryUtc,
    IReadOnlyList<long> DayTotals // sum of entry values per day with entries (UTC days)
);
