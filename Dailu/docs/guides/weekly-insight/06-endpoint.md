# Phase 6: query and endpoint

Goal: `GET /ai-coach/insights/weekly` returns the insight for last week. It never waits for the
AI: it either returns what's stored or starts the background work and says `Pending`.

---

## Step 6.1: the query

`AiCoach.Application/Features/GetWeeklyInsight/GetWeeklyInsightQuery.cs`, with no parameters
(the user comes from `ICurrentUserService`). Response:

```csharp
public sealed record WeeklyInsightResponseModel(
    DateOnly WeekStart,
    WeeklyInsightStatus Status,
    string? Title,
    string? Body,
    Id? HabitId
);
```

Handler steps:

1. `weekStart = InsightWeek.LastFinishedWeekStart(today UTC)` (`TimeProvider`).
2. Load the row for `(userId, weekStart)`.
3. **No row** → `WeeklyInsightAggregate.Request(userId, weekStart, now)`, add the entity, save.
   Saving dispatches the event, and phase 1 adds the user header. Return `Pending`.
4. **Row is `Failed` and `CanRetry`** → `Retry(now)`, save, return `Pending`.
5. **Otherwise** → return the row as it is.

## Step 6.2: two requests at once

Two tabs open the dashboard at the same moment. Both see "no row", both insert. The unique index
from phase 2 makes the second save throw `DbUpdateException` (Postgres code `23505`). Catch
**only** that one: clear the change tracker, load the row again, and return it. Only the first
save raised the event, so the AI runs once.

Check how other modules detect a unique violation. If there's a helper already, reuse it.

## Step 6.3: the endpoint

`AiCoach.Api/Endpoints/GetWeeklyInsightEndpoint.cs`, the same style as
`GetConversationsEndpoint`:

```csharp
app.MapGet("/insights/weekly", HandleAsync)
    .Produces<WeeklyInsightResponseModel>(StatusCodes.Status200OK)
    .RequireAuthorization()
    .WithName("GetWeeklyInsight");
```

Always `200` with the status in the body. That's simpler for the frontend than mixing `200`,
`202` and `204`. Map it in `AiCoachGroup.cs`.

Regenerate `openapi.json` if the frontend uses it.

---

## Verify

1. First call → `Pending`, and it's fast.
2. A few seconds later, second call → `Ready` with text.
3. A third call → the same row, and no new AI call (check the logs).
4. Stop Ollama, delete the row, call → `Pending` → `Failed`. Start Ollama, call → `Pending` →
   `Ready`.
5. Fail three times → it stays `Failed` and no new event is sent.
