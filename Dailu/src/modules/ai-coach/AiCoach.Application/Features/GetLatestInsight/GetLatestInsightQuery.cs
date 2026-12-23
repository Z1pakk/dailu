using System.Data.Common;
using AiCoach.Application.Insights;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.Features.GetLatestInsight;

/// <summary>
/// The insight about the last finished period. Never waits for the AI: when there is none yet, it
/// stores a Pending row, and that row's event starts the work in the background.
/// </summary>
public sealed record GetLatestInsightQuery(InsightPeriod Period)
    : IQuery<Result<InsightResponseModel>>;

public sealed record InsightResponseModel(
    InsightPeriod Period,
    DateOnly PeriodStart,
    InsightStatus Status,
    string? Title,
    string? Body,
    Id? HabitId,
    bool HasHabits // false for insights written before the numbers were saved
);

public sealed class GetLatestInsightQueryHandler(
    IAiCoachDbContext db,
    ICurrentUserService currentUserService,
    TimeProvider time
) : IQueryHandler<GetLatestInsightQuery, Result<InsightResponseModel>>
{
    private const string UniqueViolation = "23505"; // Postgres error code

    public async ValueTask<Result<InsightResponseModel>> Handle(
        GetLatestInsightQuery request,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUserService.UserId;
        var now = time.GetUtcNow().UtcDateTime;
        var period = request.Period;
        var start = InsightPeriodRange.LastFinished(period, DateOnly.FromDateTime(now)).Start;

        var row = await db.Insights.FirstOrDefaultAsync(
            i => i.UserId == userId && i.Period == period && i.PeriodStart == start,
            cancellationToken
        );

        if (row is null)
        {
            var requested = InsightAggregate.Request(userId, period, start, now);
            if (requested.IsFailure)
            {
                return requested.ToTargetResult<InsightResponseModel>();
            }

            row = requested.Value.ToEntity();
            db.Insights.Add(row);
        }
        else
        {
            var insight = InsightAggregate.Restore(row);
            if (!insight.RetryIfDue(now))
            {
                return await ToResponseAsync(row, cancellationToken);
            }

            insight.ApplyTo(row);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (LostRace(ex))
        {
            // another tab did the same a moment earlier: drop our event, return its row
            db.ConsumeEvents();
            row = await db
                .Insights.AsNoTracking()
                .FirstAsync(
                    i => i.UserId == userId && i.Period == period && i.PeriodStart == start,
                    cancellationToken
                );
        }

        return await ToResponseAsync(row, cancellationToken);
    }

    private static bool LostRace(DbUpdateException ex) =>
        ex is DbUpdateConcurrencyException
        || ex.InnerException is DbException { SqlState: UniqueViolation };

    private async Task<Result<InsightResponseModel>> ToResponseAsync(
        InsightEntity row,
        CancellationToken ct
    )
    {
        var hasHabits =
            row.Status == InsightStatus.Ready
            && await db.InsightHabits.AnyAsync(h => h.InsightId == row.Id, ct);

        return Result<InsightResponseModel>.Success(
            new InsightResponseModel(
                row.Period,
                row.PeriodStart,
                row.Status,
                row.Title,
                row.Body,
                row.HabitId,
                hasHabits
            )
        );
    }
}
