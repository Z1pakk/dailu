# Later: deliberately out of scope

These came up while planning and were left out on purpose. None of them blocks phases 1–7.

## "Weekly summary" switch on the profile page

`profile-main.html` already has a disabled "Weekly summary" switch. To make it real:

- a `WeeklyInsightEnabled` user setting (where the other profile settings live);
- the query in phase 6 returns a `Disabled` status and doesn't request anything when it's off;
- the card shows nothing (or a hint) for `Disabled`.

## All insights page

The rows are already stored, one per week. A paged `GET /ai-coach/insights` plus a page behind
the main nav's `Insights` placeholder (`main-nav.ts`) is all it needs. Enable the "All
insights →" button then.

## User time zone

"Last week" is Monday–Sunday in **UTC**. For a user far from UTC, a late Sunday entry can fall
into the next week. The fix is the same as in
[habit-schedule/05-later.md](../habit-schedule/05-later.md): store `TimeZoneId` on the user, and
compute `weekStart` and the stats range in their local time.

## Outbox

Right now, the event is published right after the save, inside the request. If RabbitMQ is down
at that moment, the row stays `Pending` and no event is sent. The frontend gives up after a
minute, but the row never moves.

Two ways to deal with it:

- **Now (cheap):** in phase 6, treat a `Pending` row older than ~5 minutes like `Failed`:
  `Retry()` it.
- **Properly:** the [outbox/inbox guide](../outbox-inbox/README.md). When you do it, the outbox
  dispatcher runs in the background without a user, so the outbox row needs a `UserId` column.
  Fill it from `ICurrentUserService.TryGetUserId()` when the event is saved, and have the
  dispatcher pass it to `RabbitMqPublisher` as the `x-user-id` header (phase 1).

## Push instead of polling

SignalR (or SSE, as the coach chat already uses) could push "insight ready" to the card. Not
worth it for one card that's written once a week.
