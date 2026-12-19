using AiCoach.Application.Features.CreateConversation;
using AiCoach.Domain.Entities;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SharedKernel.Endpoint;
using StrictId;

namespace AiCoach.Api.Endpoints;

internal sealed record CreateConversationResponse(Id Id);

internal static class CreateConversationEndpoint
{
    internal static IEndpointConventionBuilder MapCreateConversation(
        this IEndpointRouteBuilder app
    ) =>
        app.MapPost("/conversations", HandleAsync)
            .Produces<CreateConversationResponse>(StatusCodes.Status201Created)
            .RequireAuthorization()
            .WithName("CreateConversation");

    private static async Task<IResult> HandleAsync(
        CreateConversationCommand command,
        ISender sender,
        CancellationToken ct
    )
    {
        var result = await sender.Send(command, ct);
        if (result.IsFailure)
        {
            return result.ToTypedHttpResult();
        }

        var response = new CreateConversationResponse(result.Value.Id.ToId());
        return TypedResults.Created(
            $"{EndpointConfig.BaseApiPath}/ai-coach/conversations/{response.Id}/messages",
            response
        );
    }
}
