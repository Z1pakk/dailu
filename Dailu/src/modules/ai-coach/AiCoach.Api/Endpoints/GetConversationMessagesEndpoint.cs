using AiCoach.Application.Features.GetConversationMessages;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrictId;

namespace AiCoach.Api.Endpoints;

internal sealed record GetConversationMessagesResponse(
    IReadOnlyList<MessageResponseModel> Messages,
    bool HasMore
);

internal static class GetConversationMessagesEndpoint
{
    internal static IEndpointConventionBuilder MapGetConversationMessages(
        this IEndpointRouteBuilder app
    ) =>
        app.MapGet("/conversations/{id:strictid}/messages", HandleAsync)
            .Produces<GetConversationMessagesResponse>(StatusCodes.Status200OK)
            .RequireAuthorization()
            .WithName("GetConversationMessages");

    // Id binds from the ULID the client sends (Id.TryParse); a bad `before` is a 400.
    private static async Task<IResult> HandleAsync(
        Id id,
        Id? before,
        int? take,
        ISender sender,
        CancellationToken ct
    )
    {
        var query = new GetConversationMessagesQuery(
            id,
            before,
            take ?? GetConversationMessagesQuery.DefaultTake
        );

        var result = await sender.Send(query, ct);
        if (result.IsFailure)
        {
            return result.ToTypedHttpResult();
        }

        return TypedResults.Ok(
            new GetConversationMessagesResponse(result.Value.Messages, result.Value.HasMore)
        );
    }
}
