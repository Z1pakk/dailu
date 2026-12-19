using FluentValidation;

namespace AiCoach.Application.Features.PrepareCoachTurn;

public sealed class PrepareCoachTurnCommandValidator : AbstractValidator<PrepareCoachTurnCommand>
{
    public PrepareCoachTurnCommandValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}
