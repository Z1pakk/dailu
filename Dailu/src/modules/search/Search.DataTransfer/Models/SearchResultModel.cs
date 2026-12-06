using Search.Domain.Enums;
using StrictId;

namespace Search.DataTransfer.Models;

public sealed record SearchResultModel(
    SearchEntityType EntityType,
    Id EntityId,
    Id? HabitId,
    string? HabitName, // only set for EntryNote results
    string Text, // habit name, tag name, or the note text
    DateTime? OccurredAtUtc, // only set for EntryNote results
    bool MatchedByText,
    bool MatchedByMeaning
);
