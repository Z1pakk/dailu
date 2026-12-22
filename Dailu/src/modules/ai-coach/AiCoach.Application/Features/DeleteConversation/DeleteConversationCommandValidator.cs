using FluentValidation;

namespace AiCoach.Application.Features.DeleteConversation;

public sealed class DeleteConversationCommandValidator
    : AbstractValidator<DeleteConversationCommand>
{
    public DeleteConversationCommandValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
    }
}
