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
    string[] Match, // ["text"], ["semantic"], or both
    double Score
);

internal sealed record SearchResponse(IReadOnlyList<SearchResponseItem> Items);

internal static class SearchEndpoint
{
    internal static IEndpointConventionBuilder MapSearchEndpoint(this IEndpointRouteBuilder app)
    {
        return app.MapGet(
                "/",
                // GET /search?q=run&types=Habit&types=EntryNote — repeat the key, one value each
                async (
                    string q,
                    SearchEntityType[]? types,
                    int? take,
                    ISender sender,
                    CancellationToken ct
                ) => await HandleAsync(q, types, take, sender, ct)
            )
            .Produces<SearchResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            // .RequireRateLimiting(AiRateLimits.Search)   // add when ai-coach phase 4 creates it
            .WithName("Search")
            .WithDescription(
                "Search the current user's habits, tags, and entry notes by text and by meaning."
            );
    }

    private static async Task<IResult> HandleAsync(
        string q,
        SearchEntityType[]? types,
        int? take,
        ISender sender,
        CancellationToken ct
    )
    {
        // Binding uses Enum.TryParse, which also accepts numbers: types=7 binds to (SearchEntityType)7.
        if (types is not null && types.Any(t => !Enum.IsDefined(t)))
        {
            return TypedResults.Problem(
                title: "Invalid types",
                detail: $"Use any of: {string.Join(", ", Enum.GetNames<SearchEntityType>())}.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        // missing or empty → null, which SearchService reads as "search everything"
        IReadOnlySet<SearchEntityType>? typeSet = types is { Length: > 0 }
            ? types.ToHashSet()
            : null;

        var result = await sender.Send(
            new SearchQuery(q, typeSet, take ?? SearchQuery.DefaultTake),
            ct
        );

        if (result.IsFailure)
        {
            return result.ToTypedHttpResult();
        }

        return TypedResults.Ok(new SearchResponse(result.Value.Hits.Select(ToItem).ToList()));
    }

    private static SearchResponseItem ToItem(SearchHit h) =>
        new(
            h.EntityType,
            h.EntityId,
            h.HabitId,
            h.HabitName,
            h.DisplayText,
            h.OccurredAtUtc,
            MatchNames(h.Match),
            h.Score
        );

    private static string[] MatchNames(SearchMatch m)
    {
        var names = new List<string>(2);
        if (m.HasFlag(SearchMatch.Text))
        {
            names.Add("text");
        }

        if (m.HasFlag(SearchMatch.Semantic))
        {
            names.Add("semantic");
        }

        return [.. names];
    }
}
