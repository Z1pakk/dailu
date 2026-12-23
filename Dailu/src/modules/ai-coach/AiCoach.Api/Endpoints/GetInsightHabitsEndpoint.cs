using AiCoach.Application.Features.GetInsightHabits;
using AiCoach.Domain.Enums;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AiCoach.Api.Endpoints;

internal static class GetInsightHabitsEndpoint
{
    internal static IEndpointConventionBuilder MapGetInsightHabits(
        this IEndpointRouteBuilder app
    ) =>
        app.MapGet("/insights/{periodStart}/habits", HandleAsync)
            .Produces<GetInsightHabitsQueryResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithName("GetInsightHabits");

    private static async Task<IResult> HandleAsync(
        DateOnly periodStart,
        InsightPeriod? period,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(
            new GetInsightHabitsQuery(period ?? InsightPeriod.Weekly, periodStart),
            ct
        );
        return result.ToTypedHttpResult();
    }
}
