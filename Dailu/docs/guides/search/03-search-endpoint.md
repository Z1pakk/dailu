# Phase 3: the search endpoint

Goal: `GET /search?q=...` returns the user's habits, tags, and entry notes that match the query
**by text** — including partial words (`runn`, `morn`) and typos (`Runing`) — **or by meaning**
(`exhausted` → "completely drained after work"), and the UI gets a search box. The same query
code is exposed as `Search.DataTransfer` so `ai-coach`'s `search_notes` tool can reuse it — build
it as a reusable service, not inside the endpoint.

```
                       ┌─► text leg:     WHERE user_id = @me AND entity_type IN (@types)
                       │                 AND (text ILIKE '%q%' OR word_similarity(q, text) >= @minWord)
                       │                 ORDER BY match score DESC LIMIT 20
"runing" / "exhausted" ┤
                       │   (skipped if q < 3 chars or embedding fails)
                       └─► semantic leg: embed (search_query: ...) ──► cosine distance
                                         WHERE user_id = @me AND embedding_model = @model
                                         AND entity_type IN (@types)
                                         ORDER BY distance LIMIT 20, drop < @minSimilarity
                                │
                     RRF merge by (entity_type, entity_id) ──► top `take`
                                │
                     hydrate habit names (Habit.DataTransfer) ──► results
```

**Why two queries instead of one SQL statement.** The semantic leg needs an embedding first (an
HTTP call to the model), and it can fail or be skipped independently; the text leg can't. Two
small, separately-limited queries over one user's rows are cheap, keep each leg's filter and
threshold readable, and make "text-only fallback" a matter of not running the second one.

**Where the SQL lives.** Both legs need Postgres-only functions — `ILIKE`, `word_similarity`
(pg_trgm), and `<=>` cosine distance (pgvector). Those LINQ translations come from provider
packages that belong to `Search.Infrastructure`. So the two queries go in an `ISearchRepository`
implemented there (step 3.1), and `SearchService` in `Search.Application` keeps only the logic:
embedding the query, falling back to text-only, cutoffs, and fusion (step 3.2).

### Files in this phase

✱ = new file, ✎ = change to an existing file. The step that shows the full content is on the right.

```
src/modules/search/
  Search.Domain/
    Entities/SearchIndexEntryEntity.cs             ✎ Embedding: float[] → Vector                  3.1
  Search.Application/
    Persistence/ISearchRepository.cs               ✱ SearchScope, SearchCandidate, the 2 queries   3.1
    Features/Indexing/SearchIndexService.cs        ✎ new Vector(...) instead of .ToArray()         3.1
    Features/Search/ISearchService.cs              ✱ SearchMatch, SearchHit, ISearchService        3.2
    Features/Search/SearchService.cs               ✱ embedding, fallback, cutoffs, RRF fusion      3.2
    IntegrationServices/IHabitLookupService.cs     ✱ habit id → name, owned by search             3.2
    Setup.cs                                       ✎ + ISearchService registration                 3.2
    Features/Search/SearchQuery.cs                 ✱ query + validator + handler                   3.3
  Search.Infrastructure/
    Database/Configurations/
      SearchIndexEntryEntityConfiguration.cs       ✎ drop the float[] value converter              3.1
    Database/Repositories/SearchRepository.cs      ✱ ILIKE + trigram + cosine distance SQL         3.1
    Setup.cs                                       ✎ + repository, endpoints, integrations, DT     3.1, 3.3
    Search.Infrastructure.csproj                   ✎ + refs to Api, DataTransfer, Integrations     3.3
  Search.Integrations/
    Habits/HabitLookupService.cs                   ✱ calls IHabitDataTransferService              3.2
    Setup.cs                                       ✱ AddSearchIntegrations()                       3.2
    Search.Integrations.csproj                     ✎ + ref to Habit.DataTransfer                   3.2
  Search.Api/
    Endpoints/Search/SearchEndpoint.cs             ✱ GET /search                                   3.3
    SearchGroup.cs                                 ✱ /search group                                 3.3
    SearchApiRoot.cs                               ✱ assembly marker for AddEndpoints              3.3
    Search.Api.csproj                              ✎ + ref to Search.Application                   3.3
  Search.DataTransfer/
    Models/SearchResultModel.cs                    ✱ what other modules see                        3.3
    Services/SearchDataTransferService.cs          ✱ interface + thin wrapper over ISearchService  3.3
    Setup.cs                                       ✱ AddSearchTransferServices()                   3.3
    AssemblyReference.cs                           ✱ assembly marker, like Habit.DataTransfer      3.3
    Search.DataTransfer.csproj                     ✎ + refs to Search.Application, packages        3.3
```

Project references after this phase (arrows point at what is referenced):

```
Search.Infrastructure ──► Search.Api ──────────► Search.Application ──► Search.Domain
        │                                              ▲
        ├──────────► Search.DataTransfer ──────────────┤
        └──────────► Search.Integrations ──────────────┘
                              └──► Habit.DataTransfer (the only reference out of the module)
```

`Search.Infrastructure` is the composition root: it is the only project the host
(`Dailu.Api`) references, so it pulls in the other four and registers them all.

---

## Step 3.1: `ISearchRepository` — the two queries, in Infrastructure

**Why a repository here, when no other module has one.** Every other module's Application layer
queries its `DbContext` directly, and that works because plain EF Core LINQ is provider-neutral.
Search is different: its reads only work on Postgres (`EF.Functions.ILike`,
`EF.Functions.TrigramsWordSimilarity` from `Npgsql.EntityFrameworkCore.PostgreSQL`;
`.CosineDistance(...)` from `Pgvector.EntityFrameworkCore`). Putting those packages in
`Search.Application` would tie the Application layer to Postgres. Instead, Application states
*what* it needs and Infrastructure decides *how*. This replaces phase 1's plan of adding those two
packages to `Search.Application` — they stay in `Search.Infrastructure` only.

Keep it narrow:

- **One method per search leg. No generic `GetById` / `Add` / `Update`.** Writes stay in phase 2's
  `SearchIndexService` on `ISearchDbContext` — plain EF Core, nothing provider-specific.
- **It takes a `SearchScope`, not an `IQueryable`.** The repository applies the user filter itself,
  inside every method, so no caller can forget it or pass a query without it.
- **It returns raw candidates.** Cutoffs that are product decisions (`MinSimilarity`) and fusion
  stay in `SearchService`. `minWordSimilarity` is passed in only because it has to run inside the
  SQL `WHERE`.

### First: `Embedding` must be `Vector`, not `float[]`

`.CosineDistance(...)` has overloads only for `Vector`, `HalfVector`, and `SparseVector`. On a
`float[]` property, even one with a value converter to `Vector`, it doesn't compile. Phase 1
declares the property as `Vector` (step 1.8). If yours is `float[]`:

1. Change the property in `SearchIndexEntryEntity` to `public required Vector Embedding { get; set; }`,
   with `using Pgvector;` (`Search.Domain` references the `Pgvector` package, which is only the type, no EF).
2. In `SearchIndexEntryEntityConfiguration`, remove `.HasConversion(...)` and the `ValueComparer`,
   and keep `.HasColumnType("vector(768)")`. `UseVector()` already maps `Vector` natively.
3. In `SearchIndexService`, write `Embedding = new Vector(embedding.Vector)` instead of `.ToArray()`.
4. Run `dotnet ef migrations add`. The column type is unchanged (`vector(768)`), so the migration
   should be empty — if it is, remove it again. If it isn't, read it before keeping it.

### The contract

`Search.Application/Persistence/ISearchRepository.cs`:

```csharp
public sealed record SearchScope(
    Guid UserId,                               // always currentUser.UserId, never from the request
    IReadOnlySet<SearchEntityType>? Types,     // null = everything
    DateTime? FromUtc,                         // only constrains EntryNote rows
    DateTime? ToUtc);

public sealed record SearchCandidate(
    SearchEntityType EntityType, Id EntityId, Id? HabitId,      // StrictId, same as the entity
    DateTime? OccurredAtUtc, string Text);

public interface ISearchRepository
{
    // Substring (ILIKE) or fuzzy (word_similarity >= minWordSimilarity); substring matches first.
    Task<IReadOnlyList<SearchCandidate>> TextSearchAsync(
        SearchScope scope, string query, double minWordSimilarity, int limit, CancellationToken ct);

    // Nearest rows by cosine distance, only among rows embedded by embeddingModel.
    Task<IReadOnlyList<(SearchCandidate Row, double Distance)>> SemanticSearchAsync(
        SearchScope scope, ReadOnlyMemory<float> queryVector, string embeddingModel,
        int limit, CancellationToken ct);
}
```

`queryVector` is `ReadOnlyMemory<float>` because that is what `GenerateVectorAsync` returns. The
service passes it straight through, and only the repository wraps it in a `Vector`.

**Ids stay StrictId `Id` all the way through.** The entity types `EntityId` / `HabitId` as `Id`,
so `SearchCandidate`, `SearchHit`, and `IHabitLookupService` use `Id` too. No conversion in the
repository, and the only `Id` ↔ `Id<HabitModel>` conversion happens at the module boundary, in
`HabitLookupService` (step 3.2).

### The implementation

`Search.Infrastructure/Database/Repositories/SearchRepository.cs`:

```csharp
internal sealed class SearchRepository(ISearchDbContext db) : ISearchRepository
{
    // Partial words and typos. Model-independent: no embedding_model filter, so it keeps
    // finding every row even mid re-embedding (phase 2) or with the embedding provider down.
    public async Task<IReadOnlyList<SearchCandidate>> TextSearchAsync(
        SearchScope scope, string query, double minWordSimilarity, int limit, CancellationToken ct)
    {
        var pattern = $"%{EscapeLike(query)}%";

        return await Scoped(scope)
            .Where(x => EF.Functions.ILike(x.Text, pattern, @"\")
                        || EF.Functions.TrigramsWordSimilarity(query, x.Text) >= minWordSimilarity)
            // exact substring matches first, then the closest fuzzy ones
            .OrderByDescending(x => EF.Functions.ILike(x.Text, pattern, @"\"))
            .ThenByDescending(x => EF.Functions.TrigramsWordSimilarity(query, x.Text))
            .Take(limit)
            .Select(x => new SearchCandidate(x.EntityType, x.EntityId, x.HabitId, x.OccurredAtUtc, x.Text))
            .ToListAsync(ct);
    }

    // Meaning. Returns the distance too, so the service can apply its own cutoff.
    public async Task<IReadOnlyList<(SearchCandidate Row, double Distance)>> SemanticSearchAsync(
        SearchScope scope, ReadOnlyMemory<float> queryVector, string embeddingModel,
        int limit, CancellationToken ct)
    {
        var vector = new Vector(queryVector);

        var rows = await Scoped(scope)
            .Where(x => x.EmbeddingModel == embeddingModel)
            .Select(x => new
            {
                Row = new SearchCandidate(x.EntityType, x.EntityId, x.HabitId, x.OccurredAtUtc, x.Text),
                Distance = x.Embedding.CosineDistance(vector),
            })
            .OrderBy(x => x.Distance)
            .Take(limit)
            .ToListAsync(ct);

        return rows.Select(r => (r.Row, r.Distance)).ToList();
    }

    // The security boundary: every query starts here, so every query is filtered by user.
    private IQueryable<SearchIndexEntryEntity> Scoped(SearchScope s) =>
        db.SearchIndexEntries.AsNoTracking()
            .Where(x => x.UserId == s.UserId
                        && (s.Types == null || s.Types.Contains(x.EntityType))
                        && (s.FromUtc == null || x.OccurredAtUtc == null || x.OccurredAtUtc >= s.FromUtc)
                        && (s.ToUtc == null || x.OccurredAtUtc == null || x.OccurredAtUtc < s.ToUtc));

    private static string EscapeLike(string s) =>
        s.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
```

Register it in `AddSearchPersistence` (`Search.Infrastructure/Setup.cs`), next to the `DbContext`:

```csharp
services.AddScoped<ISearchRepository, SearchRepository>();
```

**Why `ISearchDbContext`, not `SearchDbContext`.** `EF.Functions.*` and `.CosineDistance(...)` are
static extension methods translated by the provider configured on the context (`UseNpgsql`,
`UseVector()`). They work on any `IQueryable` from that context, so the repository doesn't need
the concrete type. `AddDbContext<ISearchDbContext, SearchDbContext>` registers the interface, so
that's what it can resolve.

---

## Step 3.2: A search service

`Search.Application/Features/Search/ISearchService.cs`:

```csharp
[Flags]
public enum SearchMatch
{
    Text = 1,                   // matched as a substring or fuzzily (pg_trgm)
    Semantic = 2,               // matched by meaning (embedding)
}

public sealed record SearchHit(
    SearchEntityType EntityType,
    Id EntityId,
    Id? HabitId,
    string? HabitName,          // only set for EntryNote hits
    string DisplayText,         // habit name, tag name, or the note text itself
    DateTime? OccurredAtUtc,    // only set for EntryNote hits
    SearchMatch Match,          // which leg(s) found it — Text, Semantic, or both
    double Score                // fused RRF score; only meaningful for ordering
);

public interface ISearchService
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types,   // null = search everything
        int take,
        DateTime? fromUtc = null,                // only constrains EntryNote hits
        DateTime? toUtc = null,
        CancellationToken ct = default);
}
```

The implementation (`Search.Application/Features/Search/SearchService.cs`):

```csharp
public sealed class SearchService(
    ISearchRepository repository,       // step 3.1 — the only thing here that touches the database
    IEmbeddingGenerator<string, Embedding<float>> embedder,
    IEmbeddingTextFormatter formatter,
    IAiModelInfo modelInfo,
    ICurrentUserService currentUser,
    IHabitLookupService habits,         // Search's own interface, implemented in Search.Integrations
    ILogger<SearchService> logger
) : ISearchService
{
    private const double MinSimilarity = 0.35;       // semantic leg cutoff — tune it, see 3.5
    private const double MinWordSimilarity = 0.3;    // text leg cutoff — tune it, see 3.5
    private const int MinSemanticQueryLength = 3;    // shorter queries are text-only
    private const int PerLegLimit = 20;              // candidates per leg before fusion
    private const int RrfK = 60;                     // standard RRF constant

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(
        string query, IReadOnlySet<SearchEntityType>? types, int take,
        DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
    {
        query = query.Trim();
        take = Math.Clamp(take, 1, 25);

        var scope = new SearchScope(currentUser.UserId, types, fromUtc, toUtc);

        var textHits = await TextLegAsync(scope, query, ct);
        var semanticHits = await SemanticLegAsync(scope, query, ct);

        var fused = Fuse(textHits, semanticHits).Take(take).ToList();

        var habitIds = fused.Where(f => f.Row.HabitId is not null).Select(f => f.Row.HabitId!.Value).Distinct();
        var names = await habits.GetNamesAsync(habitIds, ct);

        return fused
            .Select(f => new SearchHit(
                f.Row.EntityType, f.Row.EntityId, f.Row.HabitId,
                f.Row.HabitId is { } id ? names.GetValueOrDefault(id) : null,
                f.Row.Text, f.Row.OccurredAtUtc, f.Match, f.Score))
            .ToList();
    }

    // Text leg: all the SQL is in the repository; this only supplies the cutoff and limit.
    private Task<IReadOnlyList<SearchCandidate>> TextLegAsync(
        SearchScope scope, string query, CancellationToken ct) =>
        repository.TextSearchAsync(scope, query, MinWordSimilarity, PerLegLimit, ct);

    // Meaning. Skipped for very short queries; degrades to "no semantic hits" if the
    // embedding provider fails, so the search still answers with text matches.
    private async Task<IReadOnlyList<SearchCandidate>> SemanticLegAsync(
        SearchScope scope, string query, CancellationToken ct)
    {
        if (query.Length < MinSemanticQueryLength)
            return [];

        ReadOnlyMemory<float> queryVector;
        try
        {
            queryVector = await embedder.GenerateVectorAsync(formatter.ForQuery(query), cancellationToken: ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Query embedding failed; returning text matches only");
            return [];
        }

        // Only the embedding call is caught. A database failure here should surface (see Verify 8).
        var rows = await repository.SemanticSearchAsync(
            scope, queryVector, modelInfo.EmbeddingModel, PerLegLimit, ct);

        return rows.Where(r => 1 - r.Distance >= MinSimilarity).Select(r => r.Row).ToList();
    }

    // Reciprocal rank fusion: only list positions matter, never the raw scores.
    private static IEnumerable<(SearchCandidate Row, SearchMatch Match, double Score)> Fuse(
        IReadOnlyList<SearchCandidate> textHits, IReadOnlyList<SearchCandidate> semanticHits) =>
        textHits.Select((row, rank) => (row, match: SearchMatch.Text, rank))
            .Concat(semanticHits.Select((row, rank) => (row, match: SearchMatch.Semantic, rank)))
            .GroupBy(x => (x.row.EntityType, x.row.EntityId))
            .Select(g => (
                Row: g.First().row,
                Match: g.Aggregate((SearchMatch)0, (m, x) => m | x.match),
                Score: g.Sum(x => 1.0 / (RrfK + x.rank + 1))))
            .OrderByDescending(x => x.Score);
}
```

`SearchService` has no `EF.Functions`, no `Vector`, and no `IQueryable`. It needs neither the
Npgsql nor the pgvector EF package, and you can unit test it with a fake `ISearchRepository`
(the fusion and fallback logic are the parts worth testing).

Register it next to the indexing service in `Search.Application/Setup.cs`:

```csharp
public static IServiceCollection AddSearchServices(this IServiceCollection services)
{
    services.AddScoped<ISearchIndexService, SearchIndexService>();
    services.AddScoped<ISearchService, SearchService>();

    return services;
}
```

**How the text leg handles each kind of input:**

| Typed | Matches | Because |
|---|---|---|
| `run`, `runn`, `morn` | "Morning run" | `ILIKE '%runn%'` — plain substring, case-insensitive |
| `Runing`, `mornin run` | "Morning run" | `word_similarity` — most trigrams shared with a part of the text |
| `ru` | "Morning run", "Running club" | substring only; trigram similarity is unreliable this short, and the semantic leg is skipped |
| `exhausted` | nothing in this leg | no shared characters with "completely drained" — the semantic leg finds it |

**Why `word_similarity`, not `similarity`.** `similarity(a, b)` compares the *whole* strings, so
`runing` against a 200-character note scores near zero even if "running" is in it.
`word_similarity(query, text)` scores the query against its best-matching *extent* of the text,
which is what a search box wants. The Npgsql EF Core provider translates
`EF.Functions.TrigramsWordSimilarity(query, text)` to it directly — no plugin needed.

**Why escape `%` and `_`.** They're `LIKE` wildcards. Without escaping, a user typing `100%`
gets a pattern that matches far more than they meant. It's not a security issue (the pattern is
a parameter, not concatenated SQL), just a correctness one.

**Why the `Where` runs before the distance computation, not after.** This is a `WHERE` clause
with an `ORDER BY` on a computed expression — Postgres evaluates the filters first (cheap,
indexed lookups on `user_id`/`entity_type`), narrowing to a small set of rows, and only
computes `CosineDistance` — the expensive part, one floating-point comparison per vector
dimension — for *those* rows. If the filter ran after the distance computation, the database
would compute cosine distance for every row belonging to every user before throwing most of the
results away. At a few thousand rows per user this barely matters, but the ordering is also
what makes the user filter a correctness guarantee rather than a performance nicety: there is no
path through this query where a row belonging to another user's data is even looked at.

**The user filter is the security boundary.** It has two halves now. `SearchService` builds
`SearchScope` from `currentUser.UserId`, never from the request or from the model. And
`SearchRepository.Scoped` applies `UserId == scope.UserId` at the start of every query. Keep both
that way. Any new repository method starts from `Scoped(...)`, never from `db.SearchIndexEntries`
directly.

### `IHabitLookupService`: reaching the habit module the approved way

Follow the existing cross-module pattern (see `HabitEntry.Integrations/Habits/Services/HabitService.cs`).
`search` owns the interface and says exactly what it needs. `Search.Integrations` is the only
project that knows the habit module exists.

`Search.Application/IntegrationServices/IHabitLookupService.cs` (an `interface`, not a `class`):

```csharp
using StrictId;

namespace Search.Application.IntegrationServices;

public interface IHabitLookupService
{
    // habit id → name. Only the current user's habits; ids that don't exist
    // or belong to someone else are simply missing from the result.
    Task<IReadOnlyDictionary<Id, string>> GetNamesAsync(
        IEnumerable<Id> habitIds, CancellationToken ct = default);
}
```

`Search.Integrations/Habits/HabitLookupService.cs`:

```csharp
using Habit.DataTransfer.Models;
using Habit.DataTransfer.Services;
using Search.Application.IntegrationServices;
using StrictId;

namespace Search.Integrations.Habits;

internal sealed class HabitLookupService(IHabitDataTransferService habits) : IHabitLookupService
{
    public async Task<IReadOnlyDictionary<Id, string>> GetNamesAsync(
        IEnumerable<Id> habitIds, CancellationToken ct = default)
    {
        var ids = habitIds.Select(id => new Id<HabitModel>(id.Value)).ToList();

        // results with no note hits: skip the cross-module call entirely
        if (ids.Count == 0)
            return new Dictionary<Id, string>();

        // already filtered to the current user inside Habit.DataTransfer
        var found = await habits.GetByIdsAsync(ids, ct);

        return found.ToDictionary(kvp => new Id(kvp.Key.Value), kvp => kvp.Value.Name);
    }
}
```

`Search.Integrations/Setup.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Search.Application.IntegrationServices;
using Search.Integrations.Habits;

namespace Search.Integrations;

public static class Setup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSearchIntegrations()
        {
            services.AddScoped<IHabitLookupService, HabitLookupService>();

            return services;
        }
    }
}
```

`Search.Integrations/Search.Integrations.csproj`. No `PropertyGroup`: target framework, nullable,
and implicit usings come from the shared build props, like every other project.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" />
    <PackageReference Include="StrictId" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Search.Application\Search.Application.csproj" />
    <ProjectReference Include="..\..\habit\Habit.DataTransfer\Habit.DataTransfer.csproj" />
  </ItemGroup>
</Project>
```

`IHabitDataTransferService` itself is registered by the habit module (`AddHabitTransferServices()`
in `Habit.Infrastructure`), so `search` only registers its own adapter.

Habit and tag hits don't need hydration at all — their `DisplayText` is already the indexed
name, no cross-module call required.

---

## Step 3.3: Query + endpoint

### The query

`Search.Application/Features/Search/SearchQuery.cs`. It holds the query, its validator, and its
handler, like `GetIntegrationSyncLogsQuery`. The validator runs automatically:
`AddValidatorsFromAssemblyContaining<ISearchApplicationRoot>()` registers it, and the shared
`ValidationBehavior` turns a failure into a 400 before the handler runs.

```csharp
using FluentValidation;
using Microsoft.Extensions.Logging;
using Search.Domain.Enums;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;

namespace Search.Application.Features.Search;

public sealed record SearchQuery(string Q, IReadOnlySet<SearchEntityType>? Types, int Take)
    : IQuery<Result<SearchQueryResponse>>
{
    public const int DefaultTake = 10;
    public const int MaxQueryLength = 200;
}

public sealed record SearchQueryResponse(IReadOnlyList<SearchHit> Hits);

public sealed class SearchQueryValidator : AbstractValidator<SearchQuery>
{
    public SearchQueryValidator()
    {
        RuleFor(x => x.Q)
            .NotEmpty().WithMessage("Search text is required.")
            .Must(q => !string.IsNullOrWhiteSpace(q)).WithMessage("Search text cannot be only whitespace.")
            .MaximumLength(SearchQuery.MaxQueryLength)
            .WithMessage($"Search text must not exceed {SearchQuery.MaxQueryLength} characters.");

        // No rule on Take: too large is clamped to 25 in SearchService, not rejected (Verify 7).
    }
}

public sealed class SearchQueryHandler(ISearchService search, ILogger<SearchQueryHandler> logger)
    : IQueryHandler<SearchQuery, Result<SearchQueryResponse>>
{
    public async ValueTask<Result<SearchQueryResponse>> Handle(
        SearchQuery request, CancellationToken cancellationToken)
    {
        try
        {
            var hits = await search.SearchAsync(
                request.Q, request.Types, request.Take, ct: cancellationToken);

            return Result<SearchQueryResponse>.Success(new SearchQueryResponse(hits));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Embedding failures never get here (SearchService falls back to text-only),
            // so this is the database. Log the details, give the client a plain message.
            logger.LogError(ex, "Search failed");
            return Result<SearchQueryResponse>.Failure("Search is temporarily unavailable.");
        }
    }
}
```

**Why the date filters aren't on the endpoint.** `fromUtc` / `toUtc` exist for `ai-coach`
("notes from last week"), which calls `ISearchService` through `Search.DataTransfer`, not through
this query. The search box doesn't need them. Add them to `SearchQuery` later if the UI ever does.

### The endpoint

`Search.Api/Endpoints/Search/SearchEndpoint.cs`, shaped like `GetIntegrationSyncLogs`.

**Why `SearchEndpoint`, not `Search`.** Other modules name the class after its folder
(`GetIntegrationSyncLogs`). Here that name would be `Search`, which is also the module's root
namespace. Inside the module, `Search.Application...` could then bind to the class instead of the
namespace and give confusing compile errors. Rename the existing `Search.cs` to avoid that.

```csharp
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Search.Application.Features.Search;
using Search.Domain.Enums;
using StrictId;

namespace Search.Api.Endpoints.Search;

internal sealed record SearchResponseItem(
    SearchEntityType EntityType,
    Id EntityId,
    Id? HabitId,
    string? HabitName,
    string DisplayText,
    DateTime? OccurredAtUtc,
    string[] Match,             // ["text"], ["semantic"], or both
    double Score);

internal sealed record SearchResponse(IReadOnlyList<SearchResponseItem> Items);

internal static class SearchEndpoint
{
    internal static IEndpointConventionBuilder MapSearchEndpoint(this IEndpointRouteBuilder app)
    {
        return app.MapGet(
                "/",
                // GET /search?q=run&types=Habit&types=EntryNote — repeat the key, one value each
                async (string q, SearchEntityType[]? types, int? take, ISender sender, CancellationToken ct) =>
                    await HandleAsync(q, types, take, sender, ct)
            )
            .Produces<SearchResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            // .RequireRateLimiting(AiRateLimits.Search)   // add when ai-coach phase 4 creates it
            .WithName("Search")
            .WithDescription("Search the current user's habits, tags, and entry notes by text and by meaning.");
    }

    private static async Task<IResult> HandleAsync(
        string q, SearchEntityType[]? types, int? take, ISender sender, CancellationToken ct)
    {
        // Binding uses Enum.TryParse, which also accepts numbers: types=7 binds to (SearchEntityType)7.
        if (types is not null && types.Any(t => !Enum.IsDefined(t)))
        {
            return TypedResults.Problem(
                title: "Invalid types",
                detail: $"Use any of: {string.Join(", ", Enum.GetNames<SearchEntityType>())}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        // missing or empty → null, which SearchService reads as "search everything"
        IReadOnlySet<SearchEntityType>? typeSet = types is { Length: > 0 } ? types.ToHashSet() : null;

        var result = await sender.Send(
            new SearchQuery(q, typeSet, take ?? SearchQuery.DefaultTake), ct);

        if (result.IsFailure)
        {
            return result.ToTypedHttpResult();
        }

        return TypedResults.Ok(new SearchResponse(result.Value.Hits.Select(ToItem).ToList()));
    }

    private static SearchResponseItem ToItem(SearchHit h) => new(
        h.EntityType, h.EntityId, h.HabitId, h.HabitName, h.DisplayText, h.OccurredAtUtc,
        MatchNames(h.Match), h.Score);

    private static string[] MatchNames(SearchMatch m)
    {
        var names = new List<string>(2);
        if (m.HasFlag(SearchMatch.Text)) names.Add("text");
        if (m.HasFlag(SearchMatch.Semantic)) names.Add("semantic");
        return [.. names];
    }
}
```

**Why map `SearchHit` to a response record, not return it directly.** `SearchHit` is the
Application's type. If it changes (for example, a reranker score in phase 4), the HTTP contract
shouldn't change by accident. It also lets `match` be a readable string array instead of a
flags number (`3`).

`Search.Api/SearchGroup.cs`. It replaces the habit endpoints that were copied in as a placeholder:

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Search.Api.Endpoints.Search;
using SharedKernel.Endpoint;

namespace Search.Api;

public sealed class SearchGroup : IEndpointGroup
{
    public void MapGroupEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/search").WithTags("Search");

        group.MapSearchEndpoint();          // GET /search?q=...&types=...&types=...&take=...
    }
}
```

`Search.Api/SearchApiRoot.cs` is the assembly marker for `AddEndpoints`, like `HabitUserApiRoot`.
Keep it, and delete the template's `Class1.cs` and the duplicate `AssemblyReference.cs`. One marker
per project is enough.

```csharp
using System.Reflection;

namespace Search.Api;

public static class SearchApiRoot
{
    public static Assembly Assembly => typeof(SearchApiRoot).Assembly;
}
```

`Search.Api/Search.Api.csproj`, the same shape as `HabitUser.Api.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="..\Search.Application\Search.Application.csproj" />
    <ProjectReference Include="..\..\..\shared\SharedKernel\SharedKernel.csproj" />
  </ItemGroup>
</Project>
```

### `Search.DataTransfer`: exposing this to `ai-coach`

Mirror `Habit.DataTransfer`. It is a thin project with its own model, wrapping `ISearchService`
for other modules to call. The current user comes from the same `ICurrentUserService` inside
`SearchService`, so a caller can't search someone else's data. The interface has no `userId`
parameter on purpose.

`Search.DataTransfer/Models/SearchResultModel.cs`:

```csharp
using Search.Domain.Enums;
using StrictId;

namespace Search.DataTransfer.Models;

public sealed record SearchResultModel(
    SearchEntityType EntityType,
    Id EntityId,
    Id? HabitId,
    string? HabitName,          // only set for EntryNote results
    string Text,                // habit name, tag name, or the note text
    DateTime? OccurredAtUtc,    // only set for EntryNote results
    bool MatchedByText,
    bool MatchedByMeaning);
```

**Why its own model, and no `Score`.** Like `HabitModel`, it is the public contract other modules
compile against, so it doesn't change when `SearchHit` does. The list comes back already ordered
best first, and the RRF score means nothing outside that ordering. Two bools replace the
Application's `SearchMatch` flags, so callers don't need an Application type.

`Search.DataTransfer/Services/SearchDataTransferService.cs` (interface and implementation in one
file, as in `HabitDataTransferService.cs`):

```csharp
using Search.Application.Features.Search;
using Search.DataTransfer.Models;
using Search.Domain.Enums;

namespace Search.DataTransfer.Services;

public interface ISearchDataTransferService
{
    // Best match first. Scoped to the current user. take is clamped to 1–25.
    Task<IReadOnlyList<SearchResultModel>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types,      // null = everything
        int take,
        DateTime? fromUtc = null,                   // only constrains EntryNote results
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default);
}

public class SearchDataTransferService(ISearchService search) : ISearchDataTransferService
{
    public async Task<IReadOnlyList<SearchResultModel>> SearchAsync(
        string query,
        IReadOnlySet<SearchEntityType>? types,
        int take,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        var hits = await search.SearchAsync(query, types, take, fromUtc, toUtc, cancellationToken);

        return hits
            .Select(h => new SearchResultModel(
                h.EntityType, h.EntityId, h.HabitId, h.HabitName, h.DisplayText, h.OccurredAtUtc,
                MatchedByText: h.Match.HasFlag(SearchMatch.Text),
                MatchedByMeaning: h.Match.HasFlag(SearchMatch.Semantic)))
            .ToList();
    }
}
```

`Search.DataTransfer/Setup.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Search.DataTransfer.Services;

namespace Search.DataTransfer;

public static class Setup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSearchTransferServices()
        {
            services.AddScoped<ISearchDataTransferService, SearchDataTransferService>();

            return services;
        }
    }
}
```

`Search.DataTransfer/AssemblyReference.cs`, the same marker as in `Habit.DataTransfer`:

```csharp
using System.Reflection;

namespace Search.DataTransfer;

public static class AssemblyReference
{
    public static Assembly Assembly => typeof(AssemblyReference).Assembly;
}
```

`Search.DataTransfer/Search.DataTransfer.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" />
    <PackageReference Include="StrictId" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Search.Application\Search.Application.csproj" />
  </ItemGroup>
</Project>
```

This is the **only** way `ai-coach`'s `search_notes` tool reaches this module's data — it never
queries `search.search_index` directly, the same isolation rule every other cross-module access
in this codebase follows. `ai-coach` references `Search.DataTransfer` only, never
`Search.Application` or `Search.Infrastructure`.

### Wire it all up in `Search.Infrastructure`

`Search.Infrastructure/Search.Infrastructure.csproj`: add the three new projects next to the
existing references. `Habit.Infrastructure.csproj` references its Api, DataTransfer, and
Integrations projects the same way.

```xml
<ItemGroup>
  <ProjectReference Include="..\..\..\shared\SharedInfrastructure\SharedInfrastructure.csproj" />
  <ProjectReference Include="..\..\..\shared\SharedKernel\SharedKernel.csproj" />
  <ProjectReference Include="..\Search.Api\Search.Api.csproj" />
  <ProjectReference Include="..\Search.Application\Search.Application.csproj" />
  <ProjectReference Include="..\Search.DataTransfer\Search.DataTransfer.csproj" />
  <ProjectReference Include="..\Search.Domain\Search.Domain.csproj" />
  <ProjectReference Include="..\Search.Integrations\Search.Integrations.csproj" />
</ItemGroup>
```

`Search.Infrastructure/Setup.cs`, in `AddSearchModule`. Replace the commented-out
`AddEndpoints` line and add the two module registrations:

```csharp
using Search.Api;
using Search.DataTransfer;
using Search.Integrations;

// ...

services.AddSearchPersistence(configuration);       // DbContext + ISearchRepository (step 3.1)

// ...

services.AddEndpoints(assemblies: SearchApiRoot.Assembly);   // finds SearchGroup

// ...

services.AddSearchServices();                       // ISearchIndexService + ISearchService
services.AddSearchIntegrations();                   // IHabitLookupService
services.AddSearchTransferServices();               // ISearchDataTransferService, for ai-coach
```

Nothing changes in `Dailu.Api`. It already calls `AddSearchModule(...)`, and that now brings the
endpoint and the cross-module services with it.

---

## Step 3.4: The search UI (Angular)

A small feature module `src/app/modules/search/`:

```
modules/search/
  search.routes.ts              path: 'search'
  api/search.api.ts              search(q, types?, take?) → GET /search
  models/search-hit.model.ts
  ui/search-box/                 search input + grouped results list
```

- In `search.api.ts`, send `types` as repeated keys: `new HttpParams({ fromObject: { q, types } })`
  with `types` as a string array produces `types=Habit&types=Tag`. Leave the key out entirely to
  search everything.
- Add `...searchRoutes` to the `app` children in `main/app.routes.ts`, and a menu item
  ("Search") in `core/layout/main-layout/main-menu/main-menu.ts`.
- Search box: debounce 250 ms, minimum **2** characters, `switchMap` to cancel stale requests.
  Partial matching makes search-as-you-type useful, so the box should start answering early;
  2-character queries are cheap because they're text-only (no embedding call).
- Highlight the typed substring in `displayText` when `match` includes `text` — it shows the user
  *why* a result appeared. Semantic-only hits have nothing to highlight, which is fine.
- Group results by `entityType` (Habits, Tags, Notes) with a small heading per group, in that
  order — habits and tags are usually what the user is looking for when they type a short query,
  notes dominate for longer, descriptive queries.
- Each result links appropriately: a habit result → the habit's detail page, a tag result → the
  habits filtered by that tag, a note result → the entries list filtered to that habit and date.
- The score isn't meaningful to users. Use it for ordering only, or show it (with `match`) only in
  development.
- Show an empty state that sets expectations: "Search looks across your **habits, tags, and
  entry notes**."

---

## Step 3.5: Tune the thresholds with real data

There are two cutoffs, one per leg: `MinSimilarity` (cosine, semantic leg) and
`MinWordSimilarity` (trigram, text leg). Fusion has no threshold of its own — RRF only reorders
what the legs let through.

### `MinSimilarity` (semantic leg)

**Why a threshold is needed at all.** Cosine similarity always returns *some* number for any two
pieces of text — even "banana" and "quantum physics" get a similarity score, just a low one.
Without a cutoff, a query with no genuinely relevant results still returns its "closest" 10 rows,
which looks to the user like 10 wrong answers instead of an honest "nothing found." `MinSimilarity`
is that cutoff, and it's an empirical constant, not something derivable from the model's
documentation — it depends on exactly how *this* embedding model spreads unrelated text across
the similarity range, which varies model to model.

`MinSimilarity` depends on the embedding model: the values that count as "similar" differ a lot
between models, and may differ between short text (habit/tag names) and long text (notes). Tune
it once:

1. Seed about 30 realistic habits, tags, and notes — copy a few weeks of your own data.
2. Run 10 queries you care about across all three types, e.g. "running", "tired", "injury",
   "rainy day", and log the top 10 with scores.
3. Pick a threshold just below the lowest score that is still clearly relevant. If short-text
   results (habits/tags) consistently need a different threshold than notes, split
   `MinSimilarity` by `EntityType` rather than forcing one number to fit both.
4. Put the value(s) in config (`Ai:Search:MinSimilarity`) rather than a constant, because they
   change when the embedding model changes.

### `MinWordSimilarity` (text leg)

Substring matches (`ILIKE`) always pass; this cutoff only decides which *fuzzy* matches count.
Unlike `MinSimilarity` it doesn't depend on the embedding model — it's a property of trigram
math — so it needs tuning once, not after every model change.

1. With the same seed data, type deliberate typos and fragments of your habit and tag names
   (`runing`, `meditaton`, `strech`, `jurnal`) and log `word_similarity(q, text)` for the top
   rows.
2. `0.3` is a reasonable start; Postgres's own default for the `<%` operator (`0.6`) is too
   strict for a search box and misses one-letter typos in short words. Raise it if unrelated
   rows with a few shared letters creep in; lower it if obvious typos miss.
3. Put it in config too (`Ai:Search:MinWordSimilarity`), next to `MinSimilarity`.

**Why both legs, not just one.** Semantic search is weak on exact tokens such as numbers, short
exact habit/tag names, and partial words, because the embedding model is optimized for
*meaning*, not *spelling* — "5k" and "5000m" are semantically close but character-wise
unrelated, while a typo'd habit name ("Runing") or a fragment ("morn") stays character-wise
close but drifts in embedding space. Trigrams work the opposite way: strong exactly where
embeddings are weak (typos, substrings) and blind where embeddings shine (synonyms,
paraphrases). Running both and fusing by rank covers more than either alone — see the README's
decision on this.

---

## ✅ Verify

1. `GET /search?q=exhausted` finds a note that says "completely drained after work", which a
   keyword search wouldn't (`match: ["semantic"]`).
2. With a habit named "Morning run": `q=runn`, `q=morn`, and `q=Runing` all return it
   (`match` includes `text`). `q=ru` returns it too, and the logs show no embedding call.
3. `q=100%` doesn't match every row — the `%` is escaped.
4. A row found by both legs (e.g. `q=running` against a "Running club" tag) ranks above rows
   found by only one, and shows `match: ["text", "semantic"]`.
5. `GET /search?q=running&types=Habit&types=Tag` only returns habit/tag matches, never notes.
   `types=Banana` and `types=7` both return 400. No `types` at all searches everything.
6. Signed in as a **second user**, the same queries return none of the first user's data. Test
   this explicitly for **both** legs; it's the most important check in this phase.
7. An empty or whitespace `q` returns 400, and `take=1000` is capped at 25.
8. With Ollama stopped, `q=runn` still returns "Morning run" (text-only), a warning is logged,
   and nothing returns a stack trace. Only a database failure should surface as an error — map
   that in the query handler to `Result.Failure` ("Search is temporarily unavailable").

Commit: `feat(search): hybrid search endpoint over habits, tags, and entry notes`.
