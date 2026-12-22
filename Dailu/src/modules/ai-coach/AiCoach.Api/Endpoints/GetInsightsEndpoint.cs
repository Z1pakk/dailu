using AiCoach.Application.Features.GetInsights;
using AiCoach.Application.Features.GetLatestInsight;
using AiCoach.Domain.Enums;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AiCoach.Api.Endpoints;

internal sealed record GetInsightsResponse(
    IReadOnlyList<InsightResponseModel> Insights,
    bool HasMore
);

internal static class GetInsightsEndpoint
{
    internal static IEndpointConventionBuilder MapGetInsights(this IEndpointRouteBuilder app) =>
        app.MapGet("/insights", HandleAsync)
            .Produces<GetInsightsResponse>(StatusCodes.Status200OK)
            .RequireAuthorization()
            .WithName("GetInsights");

    private static async Task<IResult> HandleAsync(
        InsightPeriod? period,
        DateOnly? before,
        int? take,
        ISender sender,
        CancellationToken ct
    )
    {
        var query = new GetInsightsQuery(
            period ?? InsightPeriod.Weekly,
            before,
            take ?? GetInsightsQuery.DefaultTake
        );

        var result = await sender.Send(query, ct);
        if (result.IsFailure)
        {
            return result.ToTypedHttpResult();
        }

        return TypedResults.Ok(
            new GetInsightsResponse(result.Value.Insights, result.Value.HasMore)
        );
    }
}
