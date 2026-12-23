# ✓ Phase 2: domain and database

Goal: a `InsightAggregate` that knows its own life cycle and raises the event, plus the
table with one row per user per week. No AI yet.

```
InsightAggregate
 ├─ Request(userId, period, periodStart, nowUtc) → Pending, raises InsightRequestedIntegrationEvent
 ├─ Complete(title, body, habitId, habits, habitTexts, now)  → Ready
 ├─ MarkNoData(now)                      → NoData
 ├─ Fail(now)                            → Failed, Attempts++
 └─ RetryIfDue(now)                      → Pending again (Failed or stuck, Attempts < 3), raises again
```

Follow the same split as `ConversationAggregate` / `ConversationEntity`: the aggregate has the
rules, the entity is what EF stores, `ToEntity()` / `FromEntity()` map between them.

---

## Step 2.1: the enums

`AiCoach.Domain/Enums/InsightPeriod.cs`: `None = 0`, `Weekly = 1`. The row and its unique index
carry the period, so a monthly insight later needs no new table.

`src/modules/ai-coach/AiCoach.Domain/Enums/InsightStatus.cs`:

```csharp
public enum InsightStatus
{
    Pending = 0,
    Ready = 1,
    NoData = 2,
    Failed = 3,
}
```

## Step 2.2: the integration event

`src/shared/Dailu.Events/IntegrationEvents/InsightRequestedIntegrationEvent.cs`:

```csharp
public record InsightRequestedIntegrationEvent(Id InsightId) : IIntegrationEvent;
```

Only the id, the same as `AiCoachTurnCompletedIntegrationEvent`. The handler loads the row.
The **user** is not in the event; phase 1 sends it in the header.

## Step 2.3: the entity

`AiCoach.Domain/Entities/InsightEntity.cs`:

| Field | Type | Notes |
|---|---|---|
| `Id` | `Id<InsightEntity>` | |
| `UserId` | `Guid` | |
| `Period` | `InsightPeriod` | `Weekly` for now |
| `PeriodStart` | `DateOnly` | first day of the period; a Monday when weekly |
| `Status` | `InsightStatus` | |
| `Title` | `string?` | null until Ready; max 120 |
| `Body` | `string?` | null until Ready; max 600 |
| `HabitId` | `Id?` | the habit the tip is about; null when general |
| `Attempts` | `int` | failed attempts |
| `CreatedAtUtc` | `DateTime` | |
| `RequestedAtUtc` | `DateTime` | when it last became Pending |
| `CompletedAtUtc` | `DateTime?` | when it left Pending |
| `Version` | concurrency token | same as the conversation entity |

## Step 2.4: the aggregate

`AiCoach.Domain/Aggregates/InsightAggregate.cs`. Constants on top:

```csharp
public const int TitleMaxLength = 120;
public const int BodyMaxLength = 600;
public const int MaxAttempts = 3;
```

Rules:

- `Request`: `periodStart` must be a Monday (`periodStart.DayOfWeek == DayOfWeek.Monday`), else
  `Result.BadRequest`. Sets Pending and raises the event.
- `Complete`: only from Pending. Trim title and body; empty → failure; too long → cut to the max
  (the model doesn't count characters well, so cutting is better than failing).
- `MarkNoData`: only from Pending.
- `Fail`: only from Pending. `Attempts++`.
- `RetryIfDue(now)`: back to Pending and raises the event again, at most `MaxAttempts` times.
  Returns false when nothing changed. Due means: Failed for at least 1 minute (so a polling page
  doesn't use up every attempt at once), or Pending for 5 minutes. A stuck Pending means the event
  was lost (`EventDispatcher` only logs a failed publish); it counts as a failed attempt.
- `ApplyTo(entity)`: writes the changes to the tracked row.

"Only from Pending" in the handler also covers RabbitMQ delivering the same message twice: the
second delivery sees Ready and does nothing.

## Step 2.5: DbContext and configuration

- `IAiCoachDbContext`: add `DbSet<InsightEntity> Insights`.
- `AiCoach.Infrastructure/Database/Configurations/InsightEntityConfiguration.cs`: table
  `insights` in the ai-coach schema, max lengths from the aggregate constants, enum as
  int, and:

```csharp
builder.HasIndex(x => new { x.UserId, x.Period, x.PeriodStart }).IsUnique();
```

This index is what stops two tabs creating two rows (phase 6 relies on it).

## Step 2.6: migration

Add a migration for `AiCoachDbContext` (the same way as the earlier ai-coach migrations) and run
it.

## Step 2.7: unit tests

Aggregate rules are pure logic, so test them: Request on a non-Monday fails, Complete from Ready
fails, Retry after 3 fails is refused, Request and Retry raise the event, Complete cuts a long
body.

---

## Verify

1. Tests green.
2. Migration runs. `insights` exists with the unique index (check in the DB).
