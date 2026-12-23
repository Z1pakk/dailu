using AiCoach.Domain.Enums;
using FluentValidation;

namespace AiCoach.Application.Features.GetInsightHabits;

public sealed class GetInsightHabitsQueryValidator : AbstractValidator<GetInsightHabitsQuery>
{
    public GetInsightHabitsQueryValidator()
    {
        RuleFor(x => x.Period).IsInEnum().NotEqual(InsightPeriod.None);
    }
}
