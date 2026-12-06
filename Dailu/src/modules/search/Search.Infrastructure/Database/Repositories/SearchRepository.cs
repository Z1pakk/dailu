using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Search.Application.Persistence;
using Search.Domain.Entities;

namespace Search.Infrastructure.Database.Repositories;

internal sealed class SearchRepository(ISearchDbContext db) : ISearchRepository
{
    // Partial words and typos. Model-independent: no embedding_model filter, so it keeps
    // finding every row even mid re-embedding (phase 2) or with the embedding provider down.
    public async Task<IReadOnlyList<SearchCandidate>> TextSearchAsync(
        SearchScope scope,
        string query,
        double minWordSimilarity,
        int limit,
        CancellationToken ct
    )
    {
        var pattern = $"%{EscapeLike(query)}%";

        return await Scoped(scope)
            .Where(x =>
                EF.Functions.ILike(x.Text, pattern, @"\")
                || EF.Functions.TrigramsWordSimilarity(query, x.Text) >= minWordSimilarity
            )
            // exact substring matches first, then the closest fuzzy ones
            .OrderByDescending(x => EF.Functions.ILike(x.Text, pattern, @"\"))
            .ThenByDescending(x => EF.Functions.TrigramsWordSimilarity(query, x.Text))
            .Take(limit)
            .Select(x => new SearchCandidate(
                x.EntityType,
                x.EntityId,
                x.HabitId,
                x.OccurredAtUtc,
                x.Text
            ))
            .ToListAsync(ct);
    }

    // Meaning. Returns the distance too, so the service can apply its own cutoff.
    public async Task<IReadOnlyList<(SearchCandidate Row, double Distance)>> SemanticSearchAsync(
        SearchScope scope,
        ReadOnlyMemory<float> queryVector,
        string embeddingModel,
        int limit,
        CancellationToken ct
    )
    {
        var vector = new Vector(queryVector);

        var rows = await Scoped(scope)
            .Where(x => x.EmbeddingModel == embeddingModel)
            .Select(x => new
            {
                Row = new SearchCandidate(
                    x.EntityType,
                    x.EntityId,
                    x.HabitId,
                    x.OccurredAtUtc,
                    x.Text
                ),
                Distance = x.Embedding.CosineDistance(vector),
            })
            .OrderBy(x => x.Distance)
            .Take(limit)
            .ToListAsync(ct);

        return rows.Select(r => (r.Row, r.Distance)).ToList();
    }

    // The security boundary: every query starts here, so every query is filtered by user.
    private IQueryable<SearchIndexEntryEntity> Scoped(SearchScope s) =>
        db
            .SearchIndexEntries.AsNoTracking()
            .Where(x =>
                x.UserId == s.UserId
                && (s.Types == null || s.Types.Contains(x.EntityType))
                && (s.FromUtc == null || x.OccurredAtUtc == null || x.OccurredAtUtc >= s.FromUtc)
                && (s.ToUtc == null || x.OccurredAtUtc == null || x.OccurredAtUtc < s.ToUtc)
            );

    private static string EscapeLike(string s) =>
        s.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
