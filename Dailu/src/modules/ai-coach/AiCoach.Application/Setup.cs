using AiCoach.Application.Coach;
using AiCoach.Application.Coach.Tools;
using AiCoach.Application.Insights;
using Microsoft.Extensions.DependencyInjection;

namespace AiCoach.Application;

public static class Setup
{
    public static IServiceCollection AddAiCoachServices(this IServiceCollection services)
    {
        // Scoped: each request gets tools bound to that request's user.
        services.AddScoped<CoachChatService>();
        services.AddScoped<ToolArgs>();
        services.AddScoped<ICoachTool, GetHabitsTool>();
        services.AddScoped<ICoachTool, GetHabitStatsTool>();
        services.AddScoped<ICoachTool, GetEntriesTool>();
        services.AddScoped<ICoachTool, SearchNotesTool>();
        services.AddScoped<CoachTools>();
        services.AddScoped<CoachHistoryBuilder>();
        services.AddScoped<InsightGenerator>();

        return services;
    }
}
