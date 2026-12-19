using AiCoach.Application.Features.DeleteConversation;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrictId;

namespace AiCoach.Api.Endpoints;

internal static class DeleteConversationEndpoint
{
    internal static IEndpointConventionBuilder MapDeleteConversation(
        this IEndpointRouteBuilder app
    ) =>
        app.MapDelete("/conversations/{id:strictid}", HandleAsync)
            .Produces(StatusCodes.Status204NoContent)
            .RequireAuthorization()
            .WithName("DeleteConversation");

    private static async Task<IResult> HandleAsync(Id id, ISender sender, CancellationToken ct)
    {
        var result = await sender.Send(new DeleteConversationCommand(id), ct);

        // Success → 204, NotFound → 404
        return result.ToTypedHttpResult();
    }
}
