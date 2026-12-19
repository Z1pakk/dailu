using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedInfrastructure.Persistence;
using StrictId.EFCore.ValueConverters;

namespace AiCoach.Infrastructure.Database.Configurations;

internal sealed class ConversationMessageEntityConfiguration
    : BaseEntityTypedConfiguration<ConversationMessageEntity>
{
    protected override void ConfigureEntity(EntityTypeBuilder<ConversationMessageEntity> builder)
    {
        builder.ToTable("conversation_messages");

        builder
            .Property(m => m.ConversationId)
            .HasConversion(new IdTypedToGuidConverter<ConversationEntity>());

        // no max length: a long reply must never fail to save. An explicit column type is the
        // only thing that stops DefaultStringLengthConvention from capping it at 256.
        builder.Property(m => m.Content).HasColumnType("text");

        builder
            .Property(m => m.ErrorDetail)
            .HasMaxLength(ConversationMessageEntity.ErrorDetailMaxLength);

        // history paging and the history builder: one conversation's messages in time order
        builder.HasIndex(m => new { m.ConversationId, m.CreatedAtUtc }).HasSoftDeleteFilter();
    }
}
