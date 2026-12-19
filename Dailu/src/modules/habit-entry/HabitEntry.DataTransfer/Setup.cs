using HabitEntry.DataTransfer.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HabitEntry.DataTransfer;

public static class Setup
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddHabitEntryTransferServices()
        {
            services.AddScoped<IHabitEntryDataTransferService, HabitEntryDataTransferService>();

            return services;
        }
    }
}
