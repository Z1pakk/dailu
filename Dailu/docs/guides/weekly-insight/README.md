# Weekly insight implementation guide

A step-by-step guide for the **weekly insight**: once a week the AI looks at how the user's
habits went last week and writes one short insight with one concrete tip. It replaces the
placeholder text in the dashboard's `ai-insights-card`
(`src/frontend/Dailu.ClientApp/src/app/modules/dashboard/pages/dashboard/ui/ai-insights-card/`).

It lives **inside the `ai-coach` module**. It's not a new module: it reuses the module's
`IChatClient`, its habit and entry lookups, and its RabbitMQ subscription.

You implement it yourself, phase by phase. Each phase ends with a **Verify** step. Do it,
commit, then move on, because later phases assume the earlier ones work.

Status: ✓ done · - started · no mark = not started

| Phase | File | What you end up with |
|---|---|---|
| ✓ 1 | [01-user-context_done.md](01-user-context_done.md) | RabbitMQ messages carry the user id in an `x-user-id` header, and the consumer puts it back, so `ICurrentUserService` works inside event handlers |
| ✓ 2 | [02-domain_done.md](02-domain_done.md) | `InsightAggregate` with `Pending / Ready / NoData / Failed`, the requested event, the table with a unique `(user_id, period, period_start)` |
| ✓ 3 | [03-facts_done.md](03-facts_done.md) | `InsightFactsBuilder`: plain C# that turns last week's stats into a few numbers per habit; unit tests |
| ✓ 4 | [04-generator_done.md](04-generator_done.md) | `InsightGenerator`: one `IChatClient` call, JSON out, checked |
| ✓ 5 | [05-handler_done.md](05-handler_done.md) | `InsightRequestedIntegrationEventHandler`: builds facts, generates, saves the result in the background |
| ✓ 6 | [06-endpoint_done.md](06-endpoint_done.md) | `GET /ai-coach/insights/latest`: returns the stored insight, or creates a `Pending` row and fires the event |
| ✓ 7 | [07-frontend_done.md](07-frontend_done.md) | Service with polling, and the dashboard card showing real data with loading / empty / failed states |
| — | [08-later.md](08-later.md) | The Insights page (✓ done), and what is deliberately left out: profile switch, time zone, outbox |

---

## How it fits together

```
dashboard → GET /ai-coach/insights/latest
              │
              ├─ row for last week exists → return it (Ready / NoData / Pending / Failed)
              │
              └─ no row → InsightAggregate.Request(...)  → status Pending
                           save → InsightRequestedIntegrationEvent(InsightId)
                           │      (bus adds header x-user-id from ICurrentUserService)
                           ▼
                        RabbitMQ → ai-coach consumer
                           │  scope + restore user from x-user-id
                           ▼
                        InsightRequestedIntegrationEventHandler
                           ├─ facts empty → MarkNoData()
                           ├─ AI ok       → Complete(title, body, habitId)
                           └─ AI fails    → Fail()
                           save

dashboard polls every 3 s while status = Pending
```

## Decisions already made

| Topic | Decision | Why |
|---|---|---|
| Where | Inside `ai-coach` | Reuses `IChatClient`, the lookups and the subscription; a new module would need a third AI setup and copied lookups |
| Which week | The **last finished week** (Monday–Sunday, UTC) | An insight about a half-finished week changes every day |
| When generated | **Every Monday from 06:00 UTC** by `WeeklyInsightWorker`, for users who logged something last week. A `GET` before that still creates the row | Ready before the visit, no holes in the history, no AI calls for users who logged nothing |
| Where generated | **In the background**, in a RabbitMQ event handler | The `GET` stays fast; the AI call can take seconds on Ollama |
| Stored | Yes, one row per user per week, unique `(user_id, period, period_start)` | The AI runs once a week per user; two tabs at once can't make two rows |
| No data | Stored as `NoData` | Stats get checked once a week, not on every visit |
| AI fails | `Failed`, retried on a `GET` at least 1 minute later, at most 3 attempts | A broken model or JSON doesn't block the user forever, and doesn't loop |
| User in the handler | Taken from the `x-user-id` message header, not a field on each event | Events stay clean; every future handler gets `ICurrentUserService` for free |
| Frontend updates | Polling every 3 s while `Pending`, stops after ~1 min | Simple; SignalR is not needed for one card |

## Prerequisites

- The [ai-coach guide](../ai-coach/README.md) phases 1–2 working: `IChatClient`, the lookups,
  and the RabbitMQ handler for `AiCoachTurnCompletedIntegrationEvent`.
- The [RabbitMQ guide](../rabbitmq/README.md) done: `RabbitMqIntegrationEventBus`,
  `RabbitMqPublisher`, `RabbitMqQueueConsumer`.

## Conventions used in this guide

- Snippets show the important lines, not whole files. Write the rest yourself.
- `if` statements instead of ternaries.
- Tests only for pure logic and Angular services, not components.
