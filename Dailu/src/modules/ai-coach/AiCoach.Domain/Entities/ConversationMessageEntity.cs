using AiCoach.Domain.Enums;
using StrictId;

namespace AiCoach.Domain.Entities;

public class ConversationMessageEntity : BaseEntity<Id<ConversationMessageEntity>>
{
    public const int ErrorDetailMaxLength = 500;

    public required Id<ConversationEntity> ConversationId { get; set; }
    public required ConversationRole Role { get; set; } // User | Assistant | Summary
    public required string Content { get; set; }

    public MessageStatus Status { get; set; } = MessageStatus.Completed;
    public MessageErrorCode? ErrorCode { get; set; } // set when the reply wasn't a normal one
    public string? ErrorDetail { get; set; } // debugging only, max ErrorDetailMaxLength, NEVER sent to the page

    // Only set on Summary rows: CreatedAtUtc of the newest User/Assistant message folded into
    // this summary. Messages after it are not covered and are sent in full.
    public DateTime? SummarizedUpToUtc { get; set; }
}
