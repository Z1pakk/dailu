using AiCoach.Application.Features.GetLatestInsight;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;

namespace AiCoach.Application.Features.GetInsights;

/// <summary>
/// One page of the user's finished insights of one kind, newest first. Periods without a text
/// (nothing logged, failed, still being written) are left out. With <see cref="Before"/>: only
/// periods that start earlier; a user has one insight per period, so its start is a safe cursor.
/// </summary>
public sealed record GetInsightsQuery(InsightPeriod Period, DateOnly? Before, int Take)
    : IQuery<Result<GetInsightsQueryResponse>>
{
    public const int DefaultTake = 12;
    public const int MaxTake = 52;
}

public sealed record GetInsightsQueryResponse(
    IReadOnlyList<InsightResponseModel> Insights,
    bool HasMore // earlier ones exist after the last one
);

public sealed class GetInsightsQueryHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService
) : IQueryHandler<GetInsightsQuery, Result<GetInsightsQueryResponse>>
{
    public async ValueTask<Result<GetInsightsQueryResponse>> Handle(
        GetInsightsQuery request,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUserService.UserId;
        var insights = db
            .Insights.AsNoTracking()
            .Where(i =>
                i.UserId == userId && i.Period == request.Period && i.Status == InsightStatus.Ready
            );

        if (request.Before is { } before)
        {
            insights = insights.Where(i => i.PeriodStart < before);
        }

        // one extra row: if it comes back, earlier ones exist
        var page = await insights
            .OrderByDescending(i => i.PeriodStart) // uses the unique (UserId, Period, PeriodStart) index
            .Take(request.Take + 1)
            .Select(i => new InsightResponseModel(
                i.Period,
                i.PeriodStart,
                i.Status,
                i.Title,
                i.Body,
                i.HabitId,
                i.Habits.Any()
            ))
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > request.Take;
        if (hasMore)
        {
            page.RemoveAt(page.Count - 1);
        }

        return Result<GetInsightsQueryResponse>.Success(
            new GetInsightsQueryResponse(page, hasMore)
        );
    }
}
