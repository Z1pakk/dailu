using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedInfrastructure.Persistence;
using StrictId.EFCore.ValueConverters;

namespace AiCoach.Infrastructure.Database.Configurations;

internal sealed class InsightHabitEntityConfiguration
    : BaseEntityTypedConfiguration<InsightHabitEntity>
{
    protected override void ConfigureEntity(EntityTypeBuilder<InsightHabitEntity> builder)
    {
        builder.ToTable("insight_habits");

        builder
            .Property(h => h.InsightId)
            .HasConversion(new IdTypedToGuidConverter<InsightEntity>());
        builder.Property(h => h.HabitId).HasConversion(new IdToGuidConverter());

        // no max length: the habit module decides how long a name can be
        builder.Property(h => h.Name).HasColumnType("text");
        builder.Property(h => h.Text).HasMaxLength(InsightHabitEntity.TextMaxLength);

        // one row per habit; also serves the FK
        builder.HasIndex(h => new { h.InsightId, h.HabitId }).IsUnique();
    }
}
