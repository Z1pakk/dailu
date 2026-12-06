using Microsoft.Extensions.DependencyInjection;
using Search.DataTransfer.Services;

namespace Search.DataTransfer;

public static class Setup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSearchTransferServices()
        {
            services.AddScoped<ISearchDataTransferService, SearchDataTransferService>();

            return services;
        }
    }
}
