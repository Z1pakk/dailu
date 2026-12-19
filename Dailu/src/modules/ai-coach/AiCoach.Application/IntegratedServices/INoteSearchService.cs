using StrictId;

namespace AiCoach.Application.IntegratedServices;

public sealed record NoteSearchHit(
    Id HabitEntryId,
    Id HabitId,
    string? HabitName,
    DateTime OccurredAtUtc,
    string Text
); // list order = search's rank order; Search.DataTransfer doesn't expose the raw score

public interface INoteSearchService
{
    Task<IReadOnlyList<NoteSearchHit>> SearchAsync(
        string query,
        int take,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken ct
    );
}
