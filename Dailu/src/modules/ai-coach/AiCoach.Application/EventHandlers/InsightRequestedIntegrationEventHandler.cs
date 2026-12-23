using AiCoach.Application.Coach;
using AiCoach.Application.Insights;
using AiCoach.Application.IntegratedServices;
using AiCoach.Application.Persistence;
using AiCoach.Domain.Aggregates;
using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using Dailu.Events.IntegrationEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedKernel.Event;
using SharedKernel.ResultPattern;
using SharedKernel.User;
using StrictId;

namespace AiCoach.Application.EventHandlers;

public sealed partial class InsightRequestedIntegrationEventHandler(
    IAiCoachDbContext db,
    IHabitLookupService habits,
    IHabitEntryLookupService entries,
    InsightGenerator generator,
    IAiErrorClassifier errorClassifier,
    ICurrentUserService currentUserService,
    TimeProvider time,
    ILogger<InsightRequestedIntegrationEventHandler> logger
) : IEventHandler<InsightRequestedIntegrationEvent>
{
    public async ValueTask Handle(
        InsightRequestedIntegrationEvent notification,
        CancellationToken cancellationToken
    )
    {
        var insightId = new Id<InsightEntity>(notification.InsightId);
        var row = await db.Insights.FirstOrDefaultAsync(i => i.Id == insightId, cancellationToken);

        // gone, or a redelivery of a message that was already handled
        if (row is null || row.Status != InsightStatus.Pending)
        {
            LogSkipped(notification.InsightId);
            return;
        }

        // the lookups below filter by the current user: never write one user's data to another
        if (currentUserService.TryGetUserId() != row.UserId)
        {
            LogWrongUser(notification.InsightId);
            return;
        }

        var facts = await LoadFactsAsync(
            InsightPeriodRange.From(row.Period, row.PeriodStart),
            cancellationToken
        );
        var insight = InsightAggregate.Restore(row);

        if (facts.Habits.Count == 0)
        {
            insight.MarkNoData(time.GetUtcNow().UtcDateTime);
        }
        else
        {
            await GenerateAsync(insight, facts, notification.InsightId, cancellationToken);
        }

        insight.ApplyTo(row);
        db.InsightHabits.AddRange(insight.ConsumeNewHabits());
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<InsightFacts> LoadFactsAsync(InsightPeriodRange range, CancellationToken ct)
    {
        var previous = range.Previous();

        return InsightFactsBuilder.Build(
            range,
            await habits.GetAllAsync(ct),
            await entries.GetStatsAsync(range.StartUtc, range.EndUtc, null, ct),
            await entries.GetStatsAsync(previous.StartUtc, previous.EndUtc, null, ct)
        );
    }

    private async Task GenerateAsync(
        InsightAggregate insight,
        InsightFacts facts,
        Id insightId,
        CancellationToken ct
    )
    {
        Result<GeneratedInsight> generated;
        try
        {
            generated = await generator.GenerateAsync(facts, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // rethrowing would park the message and leave the row Pending;
            // as Failed, the next GET decides about a retry
            LogProviderFailed(ex, insightId, CoachErrors.Map(ex, errorClassifier));
            insight.Fail(time.GetUtcNow().UtcDateTime);
            return;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (generated.IsFailure)
        {
            LogBadAnswer(insightId, generated.Error);
            insight.Fail(now);
            return;
        }

        var value = generated.Value;
        insight.Complete(
            value.Title,
            value.Body,
            value.HabitId,
            facts.Habits,
            value.HabitTexts,
            now
        );
    }

    [LoggerMessage(LogLevel.Information, "Insight {InsightId} is not pending; skipped")]
    partial void LogSkipped(Id insightId);

    [LoggerMessage(
        LogLevel.Error,
        "Insight {InsightId} belongs to another user than the message; skipped"
    )]
    partial void LogWrongUser(Id insightId);

    [LoggerMessage(LogLevel.Error, "AI call for insight {InsightId} failed: {ErrorCode}")]
    partial void LogProviderFailed(Exception ex, Id insightId, MessageErrorCode errorCode);

    [LoggerMessage(LogLevel.Warning, "Unusable answer for insight {InsightId}: {Error}")]
    partial void LogBadAnswer(Id insightId, string error);
}
