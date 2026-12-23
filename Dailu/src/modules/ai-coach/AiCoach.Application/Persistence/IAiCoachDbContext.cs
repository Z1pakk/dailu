using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Persistence;

namespace AiCoach.Application.Persistence;

public interface IAiCoachDbContext : IAppDbContextBase
{
    DbSet<ConversationEntity> Conversations { get; set; }
    DbSet<ConversationMessageEntity> ConversationMessages { get; set; }
    DbSet<InsightEntity> Insights { get; set; }
    DbSet<InsightHabitEntity> InsightHabits { get; set; }
}
