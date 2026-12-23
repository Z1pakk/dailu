using AiCoach.Application.Persistence;
using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SharedInfrastructure.Persistence;
using SharedKernel.User;

namespace AiCoach.Infrastructure.Database;

public sealed class AiCoachDbContext(
    DbContextOptions<AiCoachDbContext> options,
    ICurrentUserService? currentUserService = null,
    TimeProvider? timeProvider = null
) : AppDbContextBase(options, currentUserService, timeProvider), IAiCoachDbContext
{
    public string Schema => AiCoachSchema.NAME;

    public DbSet<ConversationEntity> Conversations { get; set; }
    public DbSet<ConversationMessageEntity> ConversationMessages { get; set; }
    public DbSet<InsightEntity> Insights { get; set; }
    public DbSet<InsightHabitEntity> InsightHabits { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.ApplyConfigurationsFromAssembly(AssemblyReference.Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
