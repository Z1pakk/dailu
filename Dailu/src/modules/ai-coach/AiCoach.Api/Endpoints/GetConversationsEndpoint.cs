using AiCoach.Application.Features.GetConversations;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace AiCoach.Api.Endpoints;

internal sealed record GetConversationsResponse(
    IReadOnlyList<ConversationResponseModel> Conversations
);

internal static class GetConversationsEndpoint
{
    internal static IEndpointConventionBuilder MapGetConversations(
        this IEndpointRouteBuilder app
    ) =>
        app.MapGet("/conversations", HandleAsync)
            .Produces<GetConversationsResponse>(StatusCodes.Status200OK)
            .RequireAuthorization()
            .WithName("GetConversations");

    private static async Task<IResult> HandleAsync(ISender sender, CancellationToken ct)
    {
        var result = await sender.Send(new GetConversationsQuery(), ct);
        if (result.IsFailure)
        {
            return result.ToTypedHttpResult();
        }

        return TypedResults.Ok(new GetConversationsResponse(result.Value.Conversations));
    }
}
