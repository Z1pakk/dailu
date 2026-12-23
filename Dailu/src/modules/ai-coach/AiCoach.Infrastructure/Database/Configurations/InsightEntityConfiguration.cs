using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedInfrastructure.Persistence;
using StrictId.EFCore.ValueConverters;

namespace AiCoach.Infrastructure.Database.Configurations;

internal sealed class InsightEntityConfiguration : BaseEntityTypedConfiguration<InsightEntity>
{
    protected override void ConfigureEntity(EntityTypeBuilder<InsightEntity> builder)
    {
        builder.ToTable("insights");

        builder.Property(i => i.Title).HasMaxLength(InsightAggregate.TitleMaxLength);
        builder.Property(i => i.Body).HasMaxLength(InsightAggregate.BodyMaxLength);
        builder.Property(i => i.HabitId).HasConversion(new IdToGuidConverter());

        builder
            .HasMany(i => i.Habits)
            .WithOne()
            .HasForeignKey(h => h.InsightId)
            .OnDelete(DeleteBehavior.Cascade);

        // one insight per user per period: two tabs at once can't start two AI calls
        builder
            .HasIndex(i => new
            {
                i.UserId,
                i.Period,
                i.PeriodStart,
            })
            .IsUnique();
    }
}
