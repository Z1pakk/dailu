using Search.Domain.Enums;
using StrictId;

namespace Search.Application.Persistence;

public sealed record SearchScope(
    Guid UserId, // always currentUser.UserId, never from the request
    IReadOnlySet<SearchEntityType>? Types, // null = everything
    DateTime? FromUtc, // only constrains EntryNote rows
    DateTime? ToUtc
);

public sealed record SearchCandidate(
    SearchEntityType EntityType,
    Id EntityId,
    Id? HabitId,
    DateTime? OccurredAtUtc,
    string Text
);

public interface ISearchRepository
{
    // Substring (ILIKE) or fuzzy (word_similarity >= minWordSimilarity); substring matches first.
    Task<IReadOnlyList<SearchCandidate>> TextSearchAsync(
        SearchScope scope,
        string query,
        double minWordSimilarity,
        int limit,
        CancellationToken ct
    );

    // Nearest rows by cosine distance, only among rows embedded by embeddingModel.
    Task<IReadOnlyList<(SearchCandidate Row, double Distance)>> SemanticSearchAsync(
        SearchScope scope,
        ReadOnlyMemory<float> queryVector,
        string embeddingModel,
        int limit,
        CancellationToken ct
    );
}
