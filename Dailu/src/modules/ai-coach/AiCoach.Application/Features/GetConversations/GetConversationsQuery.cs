using AiCoach.Application.Persistence;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.GetConversations;

public sealed class GetConversationsQuery : IQuery<Result<GetConversationsQueryResponse>> { }

public sealed record ConversationResponseModel(Id Id, string Title, DateTime LastMessageAtUtc);

public sealed record GetConversationsQueryResponse(
    IReadOnlyList<ConversationResponseModel> Conversations
);

public sealed class GetConversationsQueryHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService
) : IQueryHandler<GetConversationsQuery, Result<GetConversationsQueryResponse>>
{
    public async ValueTask<Result<GetConversationsQueryResponse>> Handle(
        GetConversationsQuery request,
        CancellationToken cancellationToken
    )
    {
        var conversations = await db
            .Conversations.AsNoTracking()
            .Where(c => c.UserId == currentUserService.UserId)
            .OrderByDescending(c => c.LastMessageAtUtc) // uses the (UserId, LastMessageAtUtc desc) index
            .Select(c => new ConversationResponseModel(c.Id.ToId(), c.Title, c.LastMessageAtUtc))
            .ToListAsync(cancellationToken);

        return Result<GetConversationsQueryResponse>.Success(
            new GetConversationsQueryResponse(conversations)
        );
    }
}
