using AiCoach.Domain.Enums;
using FluentValidation;

namespace AiCoach.Application.Features.GetLatestInsight;

public sealed class GetLatestInsightQueryValidator : AbstractValidator<GetLatestInsightQuery>
{
    public GetLatestInsightQueryValidator()
    {
        RuleFor(x => x.Period).IsInEnum().NotEqual(InsightPeriod.None);
    }
}
