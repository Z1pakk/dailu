# ✓ Phase 6: query and endpoint

Goal: `GET /ai-coach/insights/latest` returns the insight for last week. It never waits for the
AI: it either returns what's stored or starts the background work and says `Pending`.

---

## Step 6.1: the query

`AiCoach.Application/Features/GetLatestInsight/GetLatestInsightQuery.cs`, with the `Period`
(the user comes from `ICurrentUserService`). Response:

```csharp
public sealed record InsightResponseModel(
    InsightPeriod Period,
    DateOnly PeriodStart,
    InsightStatus Status,
    string? Title,
    string? Body,
    Id? HabitId
);
```

Handler steps:

1. `periodStart = InsightPeriodRange.LastFinished(period, today UTC).Start` (`TimeProvider`).
2. Load the row for `(userId, period, periodStart)`.
3. **No row** → `InsightAggregate.Request(userId, period, periodStart, now)`, add the entity, save.
   Saving dispatches the event, and phase 1 adds the user header. Return `Pending`.
4. **`RetryIfDue(now)` is true** (failed over a minute ago, or stuck in Pending) → save, return the
   new status.
5. **Otherwise** → return the row as it is.

## Step 6.2: two requests at once

Two tabs open the dashboard at the same moment. Both see "no row", both insert. The unique index
from phase 2 makes the second save throw `DbUpdateException` (Postgres code `23505`). Catch
**only** that one: clear the change tracker, load the row again, and return it. Only the first
save raised the event, so the AI runs once.

Check how other modules detect a unique violation. If there's a helper already, reuse it.

## Step 6.3: the endpoint

`AiCoach.Api/Endpoints/GetLatestInsightEndpoint.cs`, the same style as
`GetConversationsEndpoint`:

```csharp
// ?period=1; Weekly when left out
app.MapGet("/insights/latest", HandleAsync)
    .Produces<InsightResponseModel>(StatusCodes.Status200OK)
    .RequireAuthorization()
    .WithName("GetLatestInsight");
```

Always `200` with the status in the body. That's simpler for the frontend than mixing `200`,
`202` and `204`. Map it in `AiCoachGroup.cs`.

Regenerate `openapi.json` if the frontend uses it.

---

## Verify

1. First call → `Pending`, and it's fast.
2. A few seconds later, second call → `Ready` with text.
3. A third call → the same row, and no new AI call (check the logs).
4. Stop Ollama, delete the row, call → `Pending` → `Failed`. Start Ollama, wait a minute, call → `Pending` →
   `Ready`.
5. Fail three times → it stays `Failed` and no new event is sent.
