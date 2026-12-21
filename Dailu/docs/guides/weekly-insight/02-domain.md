# Phase 2: domain and database

Goal: a `WeeklyInsightAggregate` that knows its own life cycle and raises the event, plus the
table with one row per user per week. No AI yet.

```
WeeklyInsightAggregate
 ├─ Request(userId, weekStart, nowUtc)   → Pending, raises WeeklyInsightRequestedIntegrationEvent
 ├─ Complete(title, body, habitId, now)  → Ready
 ├─ MarkNoData(now)                      → NoData
 ├─ Fail(now)                            → Failed, Attempts++
 └─ Retry(now)                           → Pending again (only Failed, Attempts < 3), raises again
```

Follow the same split as `ConversationAggregate` / `ConversationEntity`: the aggregate has the
rules, the entity is what EF stores, `ToEntity()` / `FromEntity()` map between them.

---

## Step 2.1: the status enum

`src/modules/ai-coach/AiCoach.Domain/Enums/WeeklyInsightStatus.cs`:

```csharp
public enum WeeklyInsightStatus
{
    Pending = 0,
    Ready = 1,
    NoData = 2,
    Failed = 3,
}
```

## Step 2.2: the integration event

`src/shared/Dailu.Events/IntegrationEvents/WeeklyInsightRequestedIntegrationEvent.cs`:

```csharp
public record WeeklyInsightRequestedIntegrationEvent(Id InsightId) : IIntegrationEvent;
```

Only the id, the same as `AiCoachTurnCompletedIntegrationEvent`. The handler loads the row.
The **user** is not in the event; phase 1 sends it in the header.

## Step 2.3: the entity

`AiCoach.Domain/Entities/WeeklyInsightEntity.cs`:

| Field | Type | Notes |
|---|---|---|
| `Id` | `Id<WeeklyInsightEntity>` | |
| `UserId` | `Guid` | |
| `WeekStart` | `DateOnly` | Monday of the week the insight is about |
| `Status` | `WeeklyInsightStatus` | |
| `Title` | `string?` | null until Ready; max 120 |
| `Body` | `string?` | null until Ready; max 600 |
| `HabitId` | `Id?` | the habit the tip is about; null when general |
| `Attempts` | `int` | failed attempts |
| `CreatedAtUtc` | `DateTime` | |
| `CompletedAtUtc` | `DateTime?` | when it left Pending |
| `Version` | concurrency token | same as the conversation entity |

## Step 2.4: the aggregate

`AiCoach.Domain/Aggregates/WeeklyInsightAggregate.cs`. Constants on top:

```csharp
public const int TitleMaxLength = 120;
public const int BodyMaxLength = 600;
public const int MaxAttempts = 3;
```

Rules:

- `Request`: `weekStart` must be a Monday (`weekStart.DayOfWeek == DayOfWeek.Monday`), else
  `Result.BadRequest`. Sets Pending and raises the event.
- `Complete`: only from Pending. Trim title and body; empty → failure; too long → cut to the max
  (the model doesn't count characters well, so cutting is better than failing).
- `MarkNoData`: only from Pending.
- `Fail`: only from Pending. `Attempts++`.
- `Retry`: only from Failed **and** `Attempts < MaxAttempts`. Back to Pending, raises the event
  again. Add `public bool CanRetry` so the query can ask without trying.

"Only from Pending" in the handler also covers RabbitMQ delivering the same message twice: the
second delivery sees Ready and does nothing.

## Step 2.5: DbContext and configuration

- `IAiCoachDbContext`: add `DbSet<WeeklyInsightEntity> WeeklyInsights`.
- `AiCoach.Infrastructure/Database/Configurations/WeeklyInsightEntityConfiguration.cs`: table
  `weekly_insights` in the ai-coach schema, max lengths from the aggregate constants, enum as
  int, and:

```csharp
builder.HasIndex(x => new { x.UserId, x.WeekStart }).IsUnique();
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
2. Migration runs. `weekly_insights` exists with the unique index (check in the DB).
