using AiCoach.Application.Insights;
using AiCoach.Application.IntegratedServices;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;

namespace AiCoach.Application.Features.GetUsersDueForInsight;

/// <summary>
/// Users who logged something in the last finished period and whose insight isn't settled yet.
/// Empty before <see cref="InsightSchedule"/> says it's time. For the background job only.
/// </summary>
public sealed record GetUsersDueForInsightQuery(InsightPeriod Period) : IQuery<IReadOnlyList<Guid>>;

public sealed class GetUsersDueForInsightQueryHandler(
    IAiCoachDbContext db,
    IHabitEntryLookupService entries,
    TimeProvider time
) : IQueryHandler<GetUsersDueForInsightQuery, IReadOnlyList<Guid>>
{
    public async ValueTask<IReadOnlyList<Guid>> Handle(
        GetUsersDueForInsightQuery request,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow().UtcDateTime;
        var range = InsightPeriodRange.LastFinished(request.Period, DateOnly.FromDateTime(now));
        if (!InsightSchedule.IsDue(range, now))
        {
            return [];
        }

        var active = await entries.GetActiveUserIdsAsync(
            range.StartUtc,
            range.EndUtc,
            cancellationToken
        );

        // Pending and Failed stay in: GetLatestInsightQuery decides whether a retry is due
        var settled = await db
            .Insights.AsNoTracking()
            .Where(i => i.Period == range.Period && i.PeriodStart == range.Start)
            .Where(i =>
                i.Status == InsightStatus.Ready
                || i.Status == InsightStatus.NoData
                || i.Status == InsightStatus.Failed && i.Attempts >= InsightAggregate.MaxAttempts
            )
            .Select(i => i.UserId)
            .ToListAsync(cancellationToken);

        return active.Except(settled).ToList();
    }
}
