# Later: deliberately out of scope

These came up while planning and were left out on purpose. None of them blocks phases 1–7.

## "Weekly summary" switch on the profile page

`profile-main.html` already has a disabled "Weekly summary" switch. To make it real:

- a `WeeklyInsightEnabled` user setting (where the other profile settings live);
- the query in phase 6 returns a `Disabled` status and doesn't request anything when it's off;
- the card shows nothing (or a hint) for `Disabled`.

## ✓ All insights page (done)

- `GET /ai-coach/insights?period=&before=<periodStart>&take=12`: `Ready` rows only, newest first. The week
  is the cursor, because a user has one row per week.
- `/app/insights` (`insights-page`): last week's state on top, then the list, with "Show earlier
  weeks". The nav item and the card's "All insights →" button lead there.

## ✓ Details of every habit (done)

- Table `insight_habits` (`InsightHabitEntity`), FK to `insights`: what the AI wrote
  about each habit, and the main numbers behind it. No FK to habits, because they belong to another module.
- `GET /ai-coach/insights/{periodStart}/habits?period=`: shown as "Tips for this week" under last
  week's review on the Insights page (Figma `118:5446`), and when an earlier week is opened.
- Insights written before this have no rows: `hasHabits` is false, and the card doesn't open.

## ✓ Monday run (done)

`AiCoach.Infrastructure/Workers/WeeklyInsightWorker.cs`, a `BackgroundService` that checks every hour:

1. `GetUsersDueForInsightQuery`: nobody before Monday 06:00 UTC (`InsightSchedule`); then users with
   an entry last week and no settled insight.
2. Per user, `await using var scope = scopeFactory.CreateUserScope(userId)`, then the normal
   `GetLatestInsightQuery`. `ICurrentUserService` returns that user inside the scope. The event carries that user's id, and the rest of the flow is the same.
3. 3 seconds between users, because hosted AI providers limit requests per minute.

Checking every hour, not sleeping until Monday, means a restart only delays the run, and failed
insights are retried (up to `MaxAttempts`). With several API instances the unique index still allows
one row per user.

## Monthly insight

`InsightPeriod` has only `Weekly`. To add `Monthly`: its dates in `InsightPeriodRange`, its planned
counts in `InsightFactsBuilder` ("3 times per week" over a month), its own text in `InsightPrompt`,
a first-of-month check in `InsightAggregate.Request`, and the same value in `insight-period.enum.ts`.

## User time zone

"Last week" is Monday–Sunday in **UTC**. For a user far from UTC, a late Sunday entry can fall
into the next week. The fix is the same as in
[habit-schedule/05-later.md](../habit-schedule/05-later.md): store `TimeZoneId` on the user, and
compute `periodStart` and the stats range in their local time.

## Outbox

The event is published right after the save, inside the request. If RabbitMQ is down at that
moment, the event is lost and the row stays `Pending`. Today `RetryIfDue` asks again after
5 minutes, on the next visit.

- **Properly:** the [outbox/inbox guide](../outbox-inbox/README.md). When you do it, the outbox
  dispatcher runs in the background without a user, so the outbox row needs a `UserId` column.
  Fill it from `ICurrentUserService.TryGetUserId()` when the event is saved, and have the
  dispatcher pass it to `RabbitMqPublisher` as the `x-user-id` header (phase 1).

## Push instead of polling

SignalR (or SSE, as the coach chat already uses) could push "insight ready" to the card. Not
worth it for one card that's written once a week.
