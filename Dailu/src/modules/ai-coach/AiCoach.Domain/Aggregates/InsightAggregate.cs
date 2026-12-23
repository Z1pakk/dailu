using AiCoach.Domain.Entities;
using AiCoach.Domain.Enums;
using AiCoach.Domain.ValueObjects;
using Dailu.Events.IntegrationEvents;
using SharedKernel.ResultPattern;
using StrictId;

namespace AiCoach.Domain.Aggregates;

/// <summary>
/// One user's insight about one finished period. Written in the background: Pending until the
/// event handler completes it. Every way out of Pending checks it is still Pending, so a
/// message delivered twice changes nothing.
/// </summary>
public sealed class InsightAggregate : Aggregate
{
    public const int TitleMaxLength = 120;
    public const int BodyMaxLength = 600;
    public const int MaxAttempts = 3;

    /// <summary>Pending for longer than this: its event was lost, or its handler died.</summary>
    public static readonly TimeSpan PendingTimeout = TimeSpan.FromMinutes(5);

    /// <summary>Pause after a failure, so a polling page doesn't use up every attempt at once.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    private Id<InsightAggregate> Id { get; set; }

    private Guid UserId { get; set; }

    private InsightPeriod Period { get; set; }

    private DateOnly PeriodStart { get; set; }

    private InsightStatus Status { get; set; }

    private string? Title { get; set; }

    private string? Body { get; set; }

    private Id? HabitId { get; set; }

    /// <summary>Not saved yet. Rows that are already in the database are not loaded here.</summary>
    private List<InsightHabitEntity> NewHabits { get; set; } = [];

    private int Attempts { get; set; }

    private DateTime RequestedAtUtc { get; set; }

    private DateTime? CompletedAtUtc { get; set; }

    private InsightAggregate() { }

    public static Result<InsightAggregate> Request(
        Guid userId,
        InsightPeriod period,
        DateOnly periodStart,
        DateTime nowUtc
    )
    {
        if (period == InsightPeriod.None)
        {
            return Result<InsightAggregate>.BadRequest("An insight needs a period.");
        }

        if (period == InsightPeriod.Weekly && periodStart.DayOfWeek != DayOfWeek.Monday)
        {
            return Result<InsightAggregate>.BadRequest("A week must start on a Monday.");
        }

        var aggregate = new InsightAggregate
        {
            Id = Id<InsightAggregate>.NewId(),
            UserId = userId,
            Period = period,
            PeriodStart = periodStart,
        };
        aggregate.StartAttempt(nowUtc);

        return Result<InsightAggregate>.Success(aggregate);
    }

    public static InsightAggregate Restore(InsightEntity entity) =>
        new()
        {
            Id = entity.Id.ToId(),
            UserId = entity.UserId,
            Period = entity.Period,
            PeriodStart = entity.PeriodStart,
            Status = entity.Status,
            Title = entity.Title,
            Body = entity.Body,
            HabitId = entity.HabitId,
            Attempts = entity.Attempts,
            RequestedAtUtc = entity.RequestedAtUtc,
            CompletedAtUtc = entity.CompletedAtUtc,
            Version = entity.Version,
        };

    public Result Complete(
        string title,
        string body,
        Id? habitId,
        IReadOnlyList<HabitFact> habits,
        IReadOnlyDictionary<Id, string> habitTexts,
        DateTime nowUtc
    )
    {
        if (Status != InsightStatus.Pending)
        {
            return NotPending();
        }

        var cleanTitle = title.Trim();
        var cleanBody = body.Trim();
        if (cleanTitle.Length == 0 || cleanBody.Length == 0)
        {
            return Result.BadRequest("An insight needs a title and a body.");
        }

        // models count characters badly: cutting beats failing
        Title = Cut(cleanTitle, TitleMaxLength);
        Body = Cut(cleanBody, BodyMaxLength);
        HabitId = habitId;
        NewHabits = habits
            .Select(h => ToEntity(h, habitTexts.GetValueOrDefault(h.HabitId)))
            .ToList();
        Finish(InsightStatus.Ready, nowUtc);

        return Result.Success();
    }

    public Result MarkNoData(DateTime nowUtc)
    {
        if (Status != InsightStatus.Pending)
        {
            return NotPending();
        }

        Finish(InsightStatus.NoData, nowUtc);
        return Result.Success();
    }

    public Result Fail(DateTime nowUtc)
    {
        if (Status != InsightStatus.Pending)
        {
            return NotPending();
        }

        Attempts++;
        Finish(InsightStatus.Failed, nowUtc);
        return Result.Success();
    }

    /// <summary>
    /// Asks for the insight again when the last attempt failed or got stuck, up to
    /// <see cref="MaxAttempts"/>. Returns false when nothing changed.
    /// </summary>
    public bool RetryIfDue(DateTime nowUtc)
    {
        if (Status == InsightStatus.Pending && nowUtc - RequestedAtUtc >= PendingTimeout)
        {
            Fail(nowUtc);
            if (Attempts < MaxAttempts)
            {
                StartAttempt(nowUtc);
            }

            return true;
        }

        if (
            Status == InsightStatus.Failed
            && Attempts < MaxAttempts
            && nowUtc - CompletedAtUtc >= RetryDelay
        )
        {
            StartAttempt(nowUtc);
            return true;
        }

        return false;
    }

    public InsightEntity ToEntity()
    {
        var entity = new InsightEntity
        {
            Id = Id.ToId(),
            UserId = UserId,
            Period = Period,
            PeriodStart = PeriodStart,
        };
        ApplyTo(entity);

        return entity;
    }

    /// <summary>Writes the changes back to the tracked row this aggregate was restored from.</summary>
    public void ApplyTo(InsightEntity entity)
    {
        entity.Status = Status;
        entity.Title = Title;
        entity.Body = Body;
        entity.HabitId = HabitId;
        entity.Attempts = Attempts;
        entity.RequestedAtUtc = RequestedAtUtc;
        entity.CompletedAtUtc = CompletedAtUtc;
        entity.AddDomainEvent(ConsumeDomainEvents());
    }

    /// <summary>
    /// The habit rows to add. Add them to their DbSet: they already have ids, so EF would take
    /// rows it finds through the insight for existing ones.
    /// </summary>
    public IReadOnlyList<InsightHabitEntity> ConsumeNewHabits()
    {
        var habits = NewHabits;
        NewHabits = [];

        return habits;
    }

    private InsightHabitEntity ToEntity(HabitFact habit, string? text)
    {
        if (text is not null)
        {
            text = Cut(text.Trim(), InsightHabitEntity.TextMaxLength);
        }

        return new InsightHabitEntity
        {
            Id = Id<InsightHabitEntity>.NewId(),
            InsightId = Id.ToId(),
            HabitId = habit.HabitId,
            Name = habit.Name,
            Planned = habit.Planned,
            Done = habit.Done,
            DoneBefore = habit.DoneBefore,
            BestDay = habit.BestDay,
            LoggedDays = habit.LoggedDays.ToList(),
            Text = text,
        };
    }

    private void StartAttempt(DateTime nowUtc)
    {
        Status = InsightStatus.Pending;
        RequestedAtUtc = nowUtc;
        CompletedAtUtc = null;
        RaiseDomainEvent(new InsightRequestedIntegrationEvent(Id.ToId()));
    }

    private void Finish(InsightStatus status, DateTime nowUtc)
    {
        Status = status;
        CompletedAtUtc = nowUtc;
    }

    private static Result NotPending() => Result.BadRequest("The insight is not pending.");

    private static string Cut(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return text[..(maxLength - 1)].TrimEnd() + "…";
    }
}
