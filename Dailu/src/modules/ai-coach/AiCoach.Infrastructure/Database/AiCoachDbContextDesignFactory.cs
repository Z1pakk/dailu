using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace AiCoach.Infrastructure.Database;

internal sealed class AiCoachDbContextDesignFactory : IDesignTimeDbContextFactory<AiCoachDbContext>
{
    public AiCoachDbContext CreateDbContext(string[] args)
    {
        var basePath = Directory.GetCurrentDirectory();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString(Setup.AiCoachDbConnectionString);

        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{Setup.AiCoachDbConnectionString}' not found. Looked in: {basePath}/appsettings.json"
            );
        }

        var optionsBuilder = new DbContextOptionsBuilder<AiCoachDbContext>();
        optionsBuilder
            .UseNpgsql(
                (string?)connectionString,
                b =>
                    b.MigrationsAssembly(AssemblyReference.Assembly.GetName().Name)
                        .MigrationsHistoryTable(
                            HistoryRepository.DefaultTableName,
                            AiCoachSchema.NAME
                        )
            )
            .UseSnakeCaseNamingConvention();

        // EphemeralDataProtectionProvider is safe for design-time — migrations don't process data.
        return new AiCoachDbContext(optionsBuilder.Options);
    }
}
