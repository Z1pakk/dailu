using AiCoach.Application.Persistence;
using AiCoach.Domain.Enums;
using AiCoach.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;

namespace AiCoach.Application.Features.GetInsightHabits;

/// <summary>Every habit's numbers behind one of the user's insights, most missed first.</summary>
public sealed record GetInsightHabitsQuery(InsightPeriod Period, DateOnly PeriodStart)
    : IQuery<Result<GetInsightHabitsQueryResponse>>;

public sealed record GetInsightHabitsQueryResponse(IReadOnlyList<HabitFact> Habits);

public sealed class GetInsightHabitsQueryHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService
) : IQueryHandler<GetInsightHabitsQuery, Result<GetInsightHabitsQueryResponse>>
{
    public async ValueTask<Result<GetInsightHabitsQueryResponse>> Handle(
        GetInsightHabitsQuery request,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUserService.UserId;
        var habits = await db
            .Insights.AsNoTracking()
            .Where(i =>
                i.UserId == userId
                && i.Period == request.Period
                && i.PeriodStart == request.PeriodStart
            )
            .SelectMany(i => i.Habits)
            .OrderByDescending(h => h.Planned - h.Done)
            .ThenBy(h => h.Name)
            .Select(h => new HabitFact(
                h.HabitId,
                h.Name,
                h.Planned,
                h.Done,
                h.DoneBefore,
                h.BestDay,
                h.LoggedDays
            ))
            .ToListAsync(cancellationToken);

        if (habits.Count == 0)
        {
            return Result<GetInsightHabitsQueryResponse>.NotFound(
                "No habit details for this insight."
            );
        }

        return Result<GetInsightHabitsQueryResponse>.Success(
            new GetInsightHabitsQueryResponse(habits)
        );
    }
}
