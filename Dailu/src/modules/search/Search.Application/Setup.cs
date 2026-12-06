using Microsoft.Extensions.DependencyInjection;
using Search.Application.Features.Indexing;
using Search.Application.Features.Search;

namespace Search.Application;

public static class Setup
{
    public static IServiceCollection AddSearchServices(this IServiceCollection services)
    {
        services.AddScoped<ISearchIndexService, SearchIndexService>();
        services.AddScoped<ISearchService, SearchService>();

        return services;
    }
}
