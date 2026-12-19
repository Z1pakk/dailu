using FluentValidation;

namespace AiCoach.Application.Features.GetConversationMessages;

public sealed class GetConversationMessagesQueryValidator
    : AbstractValidator<GetConversationMessagesQuery>
{
    public GetConversationMessagesQueryValidator()
    {
        RuleFor(x => x.ConversationId).NotEmpty();
        RuleFor(x => x.Take).InclusiveBetween(1, GetConversationMessagesQuery.MaxTake);
    }
}
