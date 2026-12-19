using AiCoach.Application.IntegratedServices;
using Search.DataTransfer.Services;

namespace AiCoach.Integrations.Search;

public class NoteSearchService(ISearchDataTransferService search) : INoteSearchService
{
    public async Task<IReadOnlyList<NoteSearchHit>> SearchAsync(
        string query,
        int take,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken ct
    )
    {
        var hits = await search.SearchNotesAsync(query, take, fromUtc, toUtc, ct);

        return hits.Select(h => new NoteSearchHit(
                h.HabitEntryId,
                h.HabitId,
                h.HabitName,
                h.OccurredAtUtc,
                h.Text
            ))
            .ToList();
    }
}
