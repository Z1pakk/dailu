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
}

public class SearchDataTransferService(ISearchService search) : ISearchDataTransferService
{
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
}
