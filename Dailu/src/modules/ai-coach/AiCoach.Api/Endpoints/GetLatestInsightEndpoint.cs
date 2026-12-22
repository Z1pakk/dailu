using AiCoach.Application.Features.GetLatestInsight;
using AiCoach.Domain.Enums;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AiCoach.Api.Endpoints;

internal static class GetLatestInsightEndpoint
{
    internal static IEndpointConventionBuilder MapGetLatestInsight(
        this IEndpointRouteBuilder app
    ) =>
        app.MapGet("/insights/latest", HandleAsync)
            .Produces<InsightResponseModel>(StatusCodes.Status200OK)
            .RequireAuthorization()
            .WithName("GetLatestInsight");

    private static async Task<IResult> HandleAsync(
        InsightPeriod? period,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(
            new GetLatestInsightQuery(period ?? InsightPeriod.Weekly),
            ct
        );
        return result.ToTypedHttpResult();
    }
}
