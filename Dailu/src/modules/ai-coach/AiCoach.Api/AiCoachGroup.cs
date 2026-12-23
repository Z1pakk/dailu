using AiCoach.Api.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SharedKernel.Endpoint;

namespace AiCoach.Api;

public sealed class AiCoachGroup : IEndpointGroup
{
    public void MapGroupEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/ai-coach").WithTags("AiCoach");

        group.MapSendCoachMessage();
        group.MapCreateConversation();
        group.MapGetConversations();
        group.MapGetConversationMessages();
        group.MapDeleteConversation();
        group.MapGetLatestInsight();
        group.MapGetInsights();
        group.MapGetInsightHabits();
    }
}
