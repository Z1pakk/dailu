using Microsoft.Extensions.DependencyInjection;
using Search.Application.IntegrationServices;
using Search.Integrations.Habits;

namespace Search.Integrations;

public static class Setup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSearchIntegrations()
        {
            services.AddScoped<IHabitLookupService, HabitLookupService>();

            return services;
        }
    }
}
