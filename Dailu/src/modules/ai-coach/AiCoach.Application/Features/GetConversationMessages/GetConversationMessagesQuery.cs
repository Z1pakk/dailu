using AiCoach.Application.Persistence;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.GetConversationMessages;

/// <summary>
/// One page of a conversation's messages. Without <see cref="Before"/>: the newest
/// <see cref="Take"/>. With it: the <see cref="Take"/> messages older than that one.
/// </summary>
public sealed record GetConversationMessagesQuery(Id ConversationId, Id? Before, int Take)
    : IQuery<Result<GetConversationMessagesQueryResponse>>
{
    public const int DefaultTake = 50;
    public const int MaxTake = 100;
}

// ErrorDetail is deliberately missing: it's for debugging and never reaches the page
public sealed record MessageResponseModel(
    Id Id,
    ConversationRole Role,
    string Content,
    MessageStatus Status,
    MessageErrorCode? ErrorCode,
    DateTime CreatedAtUtc
);

public sealed record GetConversationMessagesQueryResponse(
    IReadOnlyList<MessageResponseModel> Messages, // oldest first
    bool HasMore // older messages exist before the first one
);

public sealed class GetConversationMessagesQueryHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService
) : IQueryHandler<GetConversationMessagesQuery, Result<GetConversationMessagesQueryResponse>>
{
    public async ValueTask<Result<GetConversationMessagesQueryResponse>> Handle(
        GetConversationMessagesQuery request,
        CancellationToken cancellationToken
    )
    {
        var conversationId = new Id<ConversationEntity>(request.ConversationId);

        var owned = await db.Conversations.AnyAsync(
            c => c.Id == conversationId && c.UserId == currentUserService.UserId,
            cancellationToken
        );

        // someone else's chat → 404, not 403: don't reveal that it exists
        if (!owned)
        {
            return Result<GetConversationMessagesQueryResponse>.NotFound(
                "Conversation not found."
            );
        }

        // only what the user saw: summaries are internal
        var messages = db
            .ConversationMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .Where(m => m.Role == ConversationRole.User || m.Role == ConversationRole.Assistant);

        if (request.Before is { } before)
        {
            var beforeId = new Id<ConversationMessageEntity>(before);

            // the cursor must be a message of this conversation; its time is the cut
            var beforeAtUtc = await messages
                .Where(m => m.Id == beforeId)
                .Select(m => (DateTime?)m.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            if (beforeAtUtc is null)
            {
                return Result<GetConversationMessagesQueryResponse>.NotFound(
                    "Message not found."
                );
            }

            messages = messages.Where(m => m.CreatedAtUtc < beforeAtUtc);
        }

        // newest first, one extra row: if it comes back, older messages exist
        var page = await messages
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(request.Take + 1)
            .Select(m => new
            {
                m.Id,
                m.Role,
                m.Content,
                m.Status,
                m.ErrorCode,
                m.CreatedAtUtc,
            })
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > request.Take;
        if (hasMore)
        {
            page.RemoveAt(page.Count - 1); // the extra row is the oldest one
        }

        page.Reverse(); // oldest first for the page

        var result = page.Select(m => new MessageResponseModel(
                m.Id.ToId(),
                m.Role,
                m.Content,
                m.Status,
                m.ErrorCode,
                m.CreatedAtUtc
            ))
            .ToList();

        return Result<GetConversationMessagesQueryResponse>.Success(
            new GetConversationMessagesQueryResponse(result, hasMore)
        );
    }
}
