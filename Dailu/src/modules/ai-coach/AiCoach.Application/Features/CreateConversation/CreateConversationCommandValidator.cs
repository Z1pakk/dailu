using FluentValidation;

namespace AiCoach.Application.Features.CreateConversation;

public sealed class CreateConversationCommandValidator
    : AbstractValidator<CreateConversationCommand>
{
    public CreateConversationCommandValidator()
    {
        // same limit as a message: the page sends the first message as the title
        RuleFor(x => x.Title).NotEmpty().MaximumLength(2000);
    }
}
