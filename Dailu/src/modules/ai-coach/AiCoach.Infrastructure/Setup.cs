using AiCoach.Api;
using AiCoach.Application;
using AiCoach.Application.Persistence;
using AiCoach.Infrastructure.Ai;
using AiCoach.Infrastructure.Database;
using AiCoach.Infrastructure.Pipeline;
using AiCoach.Infrastructure.Workers;
using AiCoach.Integrations;
using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedInfrastructure.CQRS;
using SharedInfrastructure.Endpoint;
using SharedInfrastructure.Event;
using SharedInfrastructure.Persistence;

namespace AiCoach.Infrastructure;

public static class Setup
{
    public const string AiCoachDbConnectionString = "AiCoachPostgresConnectionString";

    public static IServiceCollection AddAiCoachModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddAiCoachPersistence(configuration);

        services.AddScoped(
            typeof(IPipelineBehavior<,>),
            typeof(AiCoachEventDispatchingBehavior<,>)
        );

        services.AddValidatorsFromAssemblyContaining<IAiCoachApplicationRoot>();

        services.AddAiClients();

        services.AddEndpoints(assemblies: AiCoachApiRoot.Assembly);

        services.AddHandlerAssembly<IAiCoachApplicationRoot>();

        services.AddAiCoachServices();

        services.AddAiCoachIntegrations();

        services.AddIntegrationEventSubscription<IAiCoachApplicationRoot>("ai-coach");

        services.AddHostedService<WeeklyInsightWorker>();

        return services;
    }

    public static IServiceCollection AddAiCoachPersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddDbContext<IAiCoachDbContext, AiCoachDbContext>(opt =>
            opt.UseNpgsql(
                    configuration.GetRequiredConnectionString(AiCoachDbConnectionString),
                    b =>
                    {
                        b.MigrationsAssembly(AssemblyReference.Assembly.FullName)
                            .MigrationsHistoryTable(
                                HistoryRepository.DefaultTableName,
                                AiCoachSchema.NAME
                            );
                        b.EnableRetryOnFailure(
                            maxRetryCount: 3,
                            maxRetryDelay: TimeSpan.FromSeconds(30),
                            errorCodesToAdd: null
                        );
                        b.CommandTimeout(60);
                    }
                )
                .UseSnakeCaseNamingConvention()
        );

        return services;
    }
}
