using AiCoach.Application.IntegratedServices;
using AiCoach.Integrations.HabitEntries;
using AiCoach.Integrations.Habits;
using AiCoach.Integrations.Search;
using Microsoft.Extensions.DependencyInjection;

namespace AiCoach.Integrations;

public static class Setup
{
    public static IServiceCollection AddAiCoachIntegrations(this IServiceCollection services)
    {
        services.AddScoped<IHabitLookupService, HabitLookupService>();
        services.AddScoped<IHabitEntryLookupService, HabitEntryLookupService>();
        services.AddScoped<INoteSearchService, NoteSearchService>();

        return services;
    }
}
