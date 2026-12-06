using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Search.Application.Ai;
using Search.Application.IntegrationServices;
using Search.Application.Persistence;
using Search.Domain.Enums;
using SharedKernel.User;

namespace Search.Application.Features.Search;

public class SearchService(
    ISearchRepository repository,
    IEmbeddingGenerator<string, Embedding<float>> embedder,
    IEmbeddingTextFormatter formatter,
    IAiModelOptions modelOptions,
    ICurrentUserService currentUser,
    IHabitLookupService habits, // Search's own interface, implemented in Search.Integrations
    ILogger<SearchService> logger
) : ISearchService
{
    private const double MinSimilarity = 0.35; // semantic leg cutoff
    private const double MinWordSimilarity = 0.3; // text leg cutoff
    private const int MinSemanticQueryLength = 3; // shorter queries are text-only
    private const int PerLegLimit = 20; // candidates per leg before fusion
    private const int RrfK = 60; // standard RRF constant

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types,
        int take,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default
    )
    {
        query = query.Trim();

        if (string.IsNullOrEmpty(query))
        {
            return [];
        }

        take = Math.Clamp(take, 1, 25);

        var scope = new SearchScope(currentUser.UserId, types, fromUtc, toUtc);

        var textHits = await TextLegAsync(scope, query, ct);
        var semanticHits = await SemanticLegAsync(scope, query, ct);

        var fused = Fuse(textHits, semanticHits).Take(take).ToList();

        var habitIds = fused
            .Where(f => f.Row.HabitId is not null)
            .Select(f => f.Row.HabitId!.Value)
            .Distinct();
        var names = await habits.GetNamesAsync(habitIds, ct);

        return fused
            .Select(f => new SearchHit(
                f.Row.EntityType,
                f.Row.EntityId,
                f.Row.HabitId,
                f.Row.HabitId is { } id ? names.GetValueOrDefault(id) : null,
                f.Row.Text,
                f.Row.OccurredAtUtc,
                f.Match,
                f.Score
            ))
            .ToList();
    }

    // Text leg: all the SQL is in the repository; this only supplies the cutoff and limit.
    private Task<IReadOnlyList<SearchCandidate>> TextLegAsync(
        SearchScope scope,
        string query,
        CancellationToken ct
    ) => repository.TextSearchAsync(scope, query, MinWordSimilarity, PerLegLimit, ct);

    // Meaning. Skipped for very short queries; degrades to "no semantic hits" if the
    // embedding provider fails, so the search still answers with text matches.
    private async Task<IReadOnlyList<SearchCandidate>> SemanticLegAsync(
        SearchScope scope,
        string query,
        CancellationToken ct
    )
    {
        if (query.Length < MinSemanticQueryLength)
        {
            return [];
        }

        ReadOnlyMemory<float> queryVector;
        try
        {
            queryVector = await embedder.GenerateVectorAsync(
                formatter.ForQuery(query),
                cancellationToken: ct
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Query embedding failed; returning text matches only");
            return [];
        }

        // Only the embedding call is caught. A database failure here should surface (see Verify 8).
        var rows = await repository.SemanticSearchAsync(
            scope,
            queryVector,
            modelOptions.EmbeddingModel,
            PerLegLimit,
            ct
        );

        return rows.Where(r => 1 - r.Distance >= MinSimilarity).Select(r => r.Row).ToList();
    }

    // Reciprocal rank fusion: only list positions matter, never the raw scores.
    private static IEnumerable<(SearchCandidate Row, SearchMatch Match, double Score)> Fuse(
        IReadOnlyList<SearchCandidate> textHits,
        IReadOnlyList<SearchCandidate> semanticHits
    ) =>
        textHits
            .Select((row, rank) => (row, match: SearchMatch.Text, rank))
            .Concat(semanticHits.Select((row, rank) => (row, match: SearchMatch.Semantic, rank)))
            .GroupBy(x => (x.row.EntityType, x.row.EntityId))
            .Select(g =>
                (
                    Row: g.First().row,
                    Match: g.Aggregate((SearchMatch)0, (m, x) => m | x.match),
                    Score: g.Sum(x => 1.0 / (RrfK + x.rank + 1))
                )
            )
            .OrderByDescending(x => x.Score);
}
