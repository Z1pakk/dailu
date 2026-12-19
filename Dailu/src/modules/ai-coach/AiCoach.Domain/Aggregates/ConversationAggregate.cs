using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using Dailu.Events.IntegrationEvents;
using SharedKernel.ResultPattern;
using StrictId;

namespace AiCoach.Domain.Aggregates;

/// <summary>
/// A conversation and the messages added to it in this unit of work. Old messages are never
/// loaded: messages are append-only, and no rule needs them.
/// </summary>
public sealed class ConversationAggregate : Aggregate
{
    public const int MessageMaxLength = 2000;
    public const string NoAnswerText = "(no answer)";

    private readonly List<ConversationMessageEntity> _newMessages = [];

    private Id<ConversationAggregate> Id { get; set; }

    private Guid UserId { get; set; }

    private string Title { get; set; } = string.Empty;

    private DateTime LastMessageAtUtc { get; set; }

    private bool IsDeleted { get; set; }

    private ConversationAggregate() { }

    /// <summary>A new conversation, titled after its first message.</summary>
    public static Result<ConversationAggregate> Start(
        Guid userId,
        string firstMessage,
        DateTime nowUtc
    )
    {
        var title = firstMessage.Trim();
        if (title.Length == 0)
        {
            return Result<ConversationAggregate>.BadRequest("Message must not be empty.");
        }

        if (title.Length > ConversationEntity.TitleMaxLength)
        {
            title = title[..ConversationEntity.TitleMaxLength];
        }

        var aggregate = new ConversationAggregate
        {
            Id = Id<ConversationAggregate>.NewId(),
            UserId = userId,
            Title = title,
            LastMessageAtUtc = nowUtc,
        };

        return Result<ConversationAggregate>.Success(aggregate);
    }

    public static ConversationAggregate Restore(ConversationEntity entity) =>
        new()
        {
            Id = entity.Id.ToId(),
            UserId = entity.UserId,
            Title = entity.Title,
            LastMessageAtUtc = entity.LastMessageAtUtc,
            IsDeleted = entity.IsDeleted,
            Version = entity.Version, // concurrency token: must round-trip, or Update throws
        };

    /// <summary>
    /// Soft delete. The query filter then hides the conversation; its message rows stay but
    /// are only ever read through a conversation the user can still see.
    /// </summary>
    public void Delete() => IsDeleted = true;

    public Result AddUserMessage(string content, DateTime nowUtc)
    {
        var text = content.Trim();
        if (text.Length == 0 || text.Length > MessageMaxLength)
        {
            return Result.BadRequest($"Message must be 1–{MessageMaxLength} characters.");
        }

        Append(ConversationRole.User, text, MessageStatus.Completed, null, null, nowUtc);
        return Result.Success();
    }

    /// <summary>
    /// Saves the assistant reply as it was streamed (even "" when it broke) and queues the
    /// background summary check.
    /// </summary>
    public Id<ConversationMessageEntity> AddAssistantReply(
        string content,
        MessageStatus status,
        MessageErrorCode? errorCode,
        string? errorDetail,
        DateTime nowUtc
    )
    {
        // a broken reply keeps exactly what was streamed; the history builder skips empty ones
        if (status == MessageStatus.Completed && content.Length == 0)
        {
            content = NoAnswerText;
        }

        if (
            errorDetail is not null
            && errorDetail.Length > ConversationMessageEntity.ErrorDetailMaxLength
        )
        {
            errorDetail = errorDetail[..ConversationMessageEntity.ErrorDetailMaxLength];
        }

        var message = Append(
            ConversationRole.Assistant,
            content,
            status,
            errorCode,
            errorDetail,
            nowUtc
        );

        RaiseDomainEvent(new AiCoachTurnCompletedIntegrationEvent(Id.ToId()));

        return message.Id;
    }

    /// <summary>
    /// Adds a summary of the messages up to <paramref name="summarizedUpToUtc"/>. Fails when the
    /// latest summary already covers that far (redelivery, or a faster parallel run).
    /// Doesn't touch the conversation's own fields: save only the new message, no Update.
    /// </summary>
    public Result AddSummary(
        string content,
        DateTime summarizedUpToUtc,
        DateTime? latestSummarizedUpToUtc,
        DateTime nowUtc
    )
    {
        var text = content.Trim();
        if (text.Length == 0)
        {
            return Result.BadRequest("Summary must not be empty.");
        }

        if (latestSummarizedUpToUtc >= summarizedUpToUtc)
        {
            return Result.BadRequest("A newer summary already covers these messages.");
        }

        var message = new ConversationMessageEntity
        {
            Id = Id<ConversationMessageEntity>.NewId(),
            ConversationId = Id.ToId(),
            Role = ConversationRole.Summary,
            Content = text,
            CreatedAtUtc = nowUtc,
            SummarizedUpToUtc = summarizedUpToUtc,
        };
        _newMessages.Add(message); // a summary isn't a user-facing message: LastMessageAtUtc stays

        return Result.Success();
    }

    public ConversationEntity ToEntity()
    {
        var entity = new ConversationEntity
        {
            Id = Id.ToId(),
            UserId = UserId,
            Title = Title,
            LastMessageAtUtc = LastMessageAtUtc,
            IsDeleted = IsDeleted,
            Version = Version,
        };

        entity.AddDomainEvent(ConsumeDomainEvents());

        return entity;
    }

    public IReadOnlyList<ConversationMessageEntity> ConsumeNewMessages()
    {
        var messages = _newMessages.ToList();
        _newMessages.Clear();
        return messages;
    }

    private ConversationMessageEntity Append(
        ConversationRole role,
        string content,
        MessageStatus status,
        MessageErrorCode? errorCode,
        string? errorDetail,
        DateTime nowUtc
    )
    {
        var message = new ConversationMessageEntity
        {
            Id = Id<ConversationMessageEntity>.NewId(),
            ConversationId = Id.ToId(),
            Role = role,
            Content = content,
            Status = status,
            ErrorCode = errorCode,
            ErrorDetail = errorDetail,
            CreatedAtUtc = nowUtc,
        };

        _newMessages.Add(message);
        LastMessageAtUtc = nowUtc;

        return message;
    }
}
