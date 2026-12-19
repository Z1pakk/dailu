using StrictId;

namespace HabitEntry.DataTransfer.Models;

public sealed record HabitEntryModel(
    Id<HabitEntryModel> Id,
    Id HabitId,
    int Value,
    string? Notes,
    DateTime CompletedAtUtc,
    string Source
);
