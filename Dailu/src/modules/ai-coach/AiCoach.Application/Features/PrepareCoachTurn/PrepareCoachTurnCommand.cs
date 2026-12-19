using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using Mediator;
using Microsoft.EntityFrameworkCore;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.PrepareCoachTurn;

public sealed record PrepareCoachTurnCommand(Id<ConversationEntity> ConversationId, string Content)
    : ICommand<Result>;

public class PrepareCoachTurnCommandHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService,
    TimeProvider time
) : ICommandHandler<PrepareCoachTurnCommand, Result>
{
    public async ValueTask<Result> Handle(
        PrepareCoachTurnCommand request,
        CancellationToken cancellationToken
    )
    {
        var entity = await db
            .Conversations.AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.Id == request.ConversationId && c.UserId == currentUserService.UserId,
                cancellationToken
            );

        // someone else's chat → 404, not 403: don't reveal that it exists
        if (entity is null)
        {
            return Result.NotFound("Conversation not found.");
        }

        var aggregate = ConversationAggregate.Restore(entity);

        var added = aggregate.AddUserMessage(request.Content, time.GetUtcNow().UtcDateTime);
        if (added.IsFailure)
        {
            return added;
        }

        db.Conversations.Update(aggregate.ToEntity());
        db.ConversationMessages.AddRange(aggregate.ConsumeNewMessages());

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
