using StrictId;

namespace Search.DataTransfer.Models;

public sealed record NoteSearchResultModel(
    Id HabitEntryId,
    Id HabitId,
    string? HabitName,
    DateTime OccurredAtUtc,
    string Text,
    bool MatchedByText,
    bool MatchedByMeaning
);
