using AiCoach.Domain.Enums;
using FluentValidation;

namespace AiCoach.Application.Features.GetInsights;

public sealed class GetInsightsQueryValidator : AbstractValidator<GetInsightsQuery>
{
    public GetInsightsQueryValidator()
    {
        RuleFor(x => x.Period).IsInEnum().NotEqual(InsightPeriod.None);
        RuleFor(x => x.Take).InclusiveBetween(1, GetInsightsQuery.MaxTake);
    }
}
