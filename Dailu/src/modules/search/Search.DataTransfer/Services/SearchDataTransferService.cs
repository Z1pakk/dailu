using Search.Application.Features.Search;
using Search.DataTransfer.Models;
using Search.Domain.Enums;

namespace Search.DataTransfer.Services;

public interface ISearchDataTransferService
{
    /// <summary>
    /// Search for habits, notes, and entries available for other modules.
    /// </summary>
    /// <returns></returns>
    Task<IReadOnlyList<SearchResultModel>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types, // null = everything
        int take,
        DateTime? fromUtc = null, // only constrains EntryNote results
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<NoteSearchResultModel>> SearchNotesAsync(
        string query,
        int take,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default
    );
}

public class SearchDataTransferService(ISearchService search) : ISearchDataTransferService
{
    private static readonly IReadOnlySet<SearchEntityType> NotesOnly = new HashSet<SearchEntityType>
    {
        SearchEntityType.HabitEntry,
    };

    public async Task<IReadOnlyList<SearchResultModel>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types,
        int take,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default
    )
    {
        var hits = await search.SearchAsync(query, types, take, fromUtc, toUtc, cancellationToken);

        return hits.Select(h => new SearchResultModel(
                h.EntityType,
                h.EntityId,
                h.HabitId,
                h.HabitName,
                h.DisplayText,
                h.OccurredAtUtc,
                MatchedByText: h.Match.HasFlag(SearchMatch.Text),
                MatchedByMeaning: h.Match.HasFlag(SearchMatch.Semantic)
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<NoteSearchResultModel>> SearchNotesAsync(
        string query,
        int take,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default
    )
    {
        var hits = await search.SearchAsync(
            query,
            NotesOnly,
            take,
            fromUtc,
            toUtc,
            cancellationToken
        );

        return hits.Where(h => h.HabitId is not null && h.OccurredAtUtc is not null) // safety net, note hits always have both
            .Select(h => new NoteSearchResultModel(
                HabitEntryId: h.EntityId,
                HabitId: h.HabitId!.Value,
                HabitName: h.HabitName,
                OccurredAtUtc: h.OccurredAtUtc!.Value,
                Text: h.DisplayText,
                MatchedByText: h.Match.HasFlag(SearchMatch.Text),
                MatchedByMeaning: h.Match.HasFlag(SearchMatch.Semantic)
            ))
            .ToList();
    }
}
