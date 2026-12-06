using Search.Domain.Enums;
using StrictId;

namespace Search.Application.Features.Search;

[Flags]
public enum SearchMatch
{
    Text = 1, // matched as a substring or fuzzily (pg_trgm)
    Semantic = 2, // matched by meaning (embedding)
}

public sealed record SearchHit(
    SearchEntityType EntityType,
    Id EntityId,
    Id? HabitId,
    string? HabitName, // only set for EntryNote hits
    string DisplayText, // habit name, tag name, or the note text itself
    DateTime? OccurredAtUtc, // only set for EntryNote hits
    SearchMatch Match, // which leg(s) found it — Text, Semantic, or both
    double Score // fused RRF score; only meaningful for ordering
);

public interface ISearchService
{
    /// <summary>
    /// Main search API.
    /// </summary>
    Task<IReadOnlyList<SearchHit>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types, // null = search everything
        int take,
        DateTime? fromUtc = null, // only constrains EntryNote hits
        DateTime? toUtc = null,
        CancellationToken ct = default
    );
}
