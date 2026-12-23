using AiCoach.Application.Insights;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.GetInsightHabits;

/// <summary>What one of the user's insights says about every habit, most missed first.</summary>
public sealed record GetInsightHabitsQuery(InsightPeriod Period, DateOnly PeriodStart)
    : IQuery<Result<GetInsightHabitsQueryResponse>>;

public sealed record GetInsightHabitsQueryResponse(IReadOnlyList<InsightHabitResponseModel> Habits);

public sealed record InsightHabitResponseModel(Id HabitId, string Name, string Text);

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
        var rows = await db
            .Insights.AsNoTracking()
            .Where(i =>
                i.UserId == userId
                && i.Period == request.Period
                && i.PeriodStart == request.PeriodStart
            )
            .SelectMany(i => i.Habits)
            .OrderByDescending(h => h.Planned - h.Done)
            .ThenBy(h => h.Name)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return Result<GetInsightHabitsQueryResponse>.NotFound(
                "No habit details for this insight."
            );
        }

        var habits = rows.Select(h => new InsightHabitResponseModel(
                h.HabitId,
                h.Name,
                h.Text ?? HabitPlainText.From(h.Planned, h.Done, h.LoggedDays.Count)
            ))
            .ToList();

        return Result<GetInsightHabitsQueryResponse>.Success(
            new GetInsightHabitsQueryResponse(habits)
        );
    }
}
