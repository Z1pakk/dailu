using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedInfrastructure.Persistence;

namespace AiCoach.Infrastructure.Database.Configurations;

internal sealed class ConversationEntityConfiguration
    : BaseEntityTypedConfiguration<ConversationEntity>
{
    protected override void ConfigureEntity(EntityTypeBuilder<ConversationEntity> builder)
    {
        builder.ToTable("conversations");

        builder.Property(c => c.Title).HasMaxLength(ConversationEntity.TitleMaxLength);

        builder
            .HasMany(c => c.Messages)
            .WithOne()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        // the chat list: one user's conversations, newest first
        builder
            .HasIndex(c => new { c.UserId, c.LastMessageAtUtc })
            .IsDescending(false, true)
            .HasSoftDeleteFilter();
    }
}
