using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.CreateConversation;

public sealed record CreateConversationCommand(string Title)
    : ICommand<Result<CreateConversationCommandResponse>>;

public sealed record CreateConversationCommandResponse(Id<ConversationEntity> Id);

public sealed class CreateConversationCommandHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService,
    TimeProvider time
) : ICommandHandler<CreateConversationCommand, Result<CreateConversationCommandResponse>>
{
    public async ValueTask<Result<CreateConversationCommandResponse>> Handle(
        CreateConversationCommand request,
        CancellationToken cancellationToken
    )
    {
        // the aggregate trims the title and cuts it to TitleMaxLength
        var started = ConversationAggregate.Start(
            currentUserService.UserId,
            request.Title,
            time.GetUtcNow().UtcDateTime
        );
        if (started.IsFailure)
        {
            return started.ToTargetResult<CreateConversationCommandResponse>();
        }

        var conversation = started.Value.ToEntity();

        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);

        return Result<CreateConversationCommandResponse>.Success(
            new CreateConversationCommandResponse(conversation.Id)
        );
    }
}
