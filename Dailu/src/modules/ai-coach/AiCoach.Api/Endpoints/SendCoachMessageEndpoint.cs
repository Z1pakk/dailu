using AiCoach.Application.Coach;
using AiCoach.Application.Features.PrepareCoachTurn;
using AiCoach.Domain.Entities;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrictId;

namespace AiCoach.Api.Endpoints;

internal static class SendCoachMessageEndpoint
{
    internal static IEndpointConventionBuilder MapSendCoachMessage(
        this IEndpointRouteBuilder app
    ) =>
        app.MapPost("/conversations/{id:guid}/messages", HandleAsync)
            .RequireAuthorization()
            // .RequireRateLimiting(AiRateLimits.Chat)   // add in phase 4, which creates AiRateLimits
            .WithName("SendCoachMessage");

    private static async Task<IResult> HandleAsync(
        Guid id,
        PrepareCoachTurnCommand command,
        ISender sender,
        CoachChatService coach,
        CancellationToken ct
    )
    {
        var conversationId = new Id<ConversationEntity>(id);
        var prepared = await sender.Send(command with { ConversationId = conversationId }, ct);
        if (prepared.IsFailure)
        {
            return prepared.ToTypedHttpResult(); // 400 / 404 before any streaming
        }

        return TypedResults.ServerSentEvents(coach.StreamReplyAsync(conversationId, ct));
    }
}
