using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.AI;
using SharedKernel.Endpoint;

namespace AiCoach.Api;

public sealed class AiCoachGroup : IEndpointGroup
{
    public void MapGroupEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/ai-coach").WithTags("AiCoach");

        // TEMPORARY (guide phase 1.5): proves IChatClient resolves. Delete after phase 2.
        group
            .MapGet(
                "/ping",
                async (IChatClient chat, CancellationToken ct) =>
                {
                    var reply = await chat.GetResponseAsync(
                        "Reply with exactly: pong",
                        cancellationToken: ct
                    );
                    return TypedResults.Ok(new { reply = reply.Text });
                }
            )
            .RequireAuthorization();
    }
}
