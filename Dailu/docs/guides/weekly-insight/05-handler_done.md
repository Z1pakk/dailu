# ✓ Phase 5: the background handler

Goal: when `InsightRequestedIntegrationEvent` arrives, build the facts, generate, and save
the result. This is where the AI runs.

The ai-coach subscription (`services.AddIntegrationEventSubscription<IAiCoachApplicationRoot>("ai-coach")`
in `AiCoach.Infrastructure/Setup.cs`) finds handlers by scanning the assembly, so a new
`IEventHandler<>` is picked up without extra registration.

---

## Step 5.1: the handler

`AiCoach.Application/EventHandlers/InsightRequestedIntegrationEventHandler.cs`. Same shape
as `AiCoachTurnCompletedIntegrationEventHandler`. Inject:

- `IAiCoachDbContext db`
- `IHabitLookupService habits`
- `IHabitEntryLookupService entries`
- `InsightGenerator generator`
- `TimeProvider time`
- `ILogger<...>`

Steps in `Handle`:

1. **Load** the row by `notification.InsightId`. Missing → log and return.
2. **Rebuild the aggregate** from the entity. **Not `Pending` → return.** That makes redelivery
   safe.
3. **Load the data.** `habits.GetAllAsync(ct)` and `entries.GetStatsAsync(...)` for last week
   and the week before (`habitId: null` = all habits). These read `ICurrentUserService`, and
   phase 1 makes that the right user.
4. **Build the facts** (`InsightFactsBuilder.Build`). Empty → `MarkNoData`, save, return.
5. **Generate.**
   - Success → `Complete(title, body, habitId, facts.Habits, habitTexts, now)`, and add
     `ConsumeNewHabits()` to `db.InsightHabits`.
   - Failure result → `Fail(now)`.
   - Exception from the AI client → catch it, log with the `IAiErrorClassifier` kind, then
     `Fail(now)`.
6. **Save.**

## Step 5.2: why catch the AI exception

Without the catch, the consumer retries the message (`RabbitMqQueueConsumer`, `MaxAttempts`) and
then parks it. The row would stay `Pending` forever, and the frontend would poll forever.
Catching it turns the failure into `Failed`, and the next `GET` decides about a retry
(phase 6).

Don't catch exceptions from the **database** save. Let those go to the consumer's normal retry.

## Step 5.3: check the user

Add one safety check in step 2: `row.UserId` must equal `currentUser.UserId`. If not, log an
error and return. It means phase 1's header is missing or wrong, and you'd rather know than
write someone else's insight.

---

## Verify

1. Insert a `Pending` row for your user by hand (or wait for phase 6) and publish the event. A
   quick way: temporarily raise it from an existing endpoint.
2. Ollama running → the row becomes `Ready` with title and body.
3. Stop Ollama → the row becomes `Failed`, `attempts = 1`, and the message is acked (not parked).
4. A user with no entries last week → `NoData`.
