using StrictId;

namespace AiCoach.Domain.Entities;

public class ConversationEntity : BaseEntity<Id<ConversationEntity>>
{
    public const int TitleMaxLength = 80;

    public required Guid UserId { get; set; }
    public required string Title { get; set; } // first user message, trimmed to TitleMaxLength
    public DateTime LastMessageAtUtc { get; set; }
    public virtual ICollection<ConversationMessageEntity> Messages { get; set; } = [];
}
