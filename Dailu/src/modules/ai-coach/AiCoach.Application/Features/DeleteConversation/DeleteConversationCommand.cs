using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.DeleteConversation;

public sealed record DeleteConversationCommand(Id ConversationId) : ICommand<Result>;

public sealed class DeleteConversationCommandHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService
) : ICommandHandler<DeleteConversationCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteConversationCommand request,
        CancellationToken cancellationToken
    )
    {
        var conversationId = new Id<ConversationEntity>(request.ConversationId);

        var entity = await db
            .Conversations.AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.Id == conversationId && c.UserId == currentUserService.UserId,
                cancellationToken
            );

        // someone else's chat (or already deleted) → 404, not 403: don't reveal that it exists
        if (entity is null)
        {
            return Result.NotFound("Conversation not found.");
        }

        var aggregate = ConversationAggregate.Restore(entity);
        aggregate.Delete();

        db.Conversations.Update(aggregate.ToEntity());
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
