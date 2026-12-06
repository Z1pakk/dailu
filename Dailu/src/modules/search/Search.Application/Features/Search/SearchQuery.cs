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
            .NotEmpty()
            .WithMessage("Search text is required.")
            .Must(q => !string.IsNullOrWhiteSpace(q))
            .WithMessage("Search text cannot be only whitespace.")
            .MaximumLength(SearchQuery.MaxQueryLength)
            .WithMessage($"Search text must not exceed {SearchQuery.MaxQueryLength} characters.");

        // No rule on Take: too large is clamped to 25 in SearchService, not rejected (Verify 7).
    }
}

public sealed class SearchQueryHandler(ISearchService search, ILogger<SearchQueryHandler> logger)
    : IQueryHandler<SearchQuery, Result<SearchQueryResponse>>
{
    public async ValueTask<Result<SearchQueryResponse>> Handle(
        SearchQuery request,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var hits = await search.SearchAsync(
                request.Q,
                request.Types,
                request.Take,
                ct: cancellationToken
            );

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
