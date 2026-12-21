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
| 1 | [01-user-context.md](01-user-context.md) | RabbitMQ messages carry the user id in an `x-user-id` header, and the consumer puts it back, so `ICurrentUserService` works inside event handlers |
| 2 | [02-domain.md](02-domain.md) | `WeeklyInsightAggregate` with `Pending / Ready / NoData / Failed`, the requested event, the table with a unique `(user_id, week_start)` |
| 3 | [03-facts.md](03-facts.md) | `WeeklyFactsBuilder`: plain C# that turns last week's stats into a few numbers per habit; unit tests |
| 4 | [04-generator.md](04-generator.md) | `WeeklyInsightGenerator`: one `IChatClient` call, JSON out, checked |
| 5 | [05-handler.md](05-handler.md) | `WeeklyInsightRequestedIntegrationEventHandler`: builds facts, generates, saves the result in the background |
| 6 | [06-endpoint.md](06-endpoint.md) | `GET /ai-coach/insights/weekly`: returns the stored insight, or creates a `Pending` row and fires the event |
| 7 | [07-frontend.md](07-frontend.md) | Service with polling, and the dashboard card showing real data with loading / empty / failed states |
| — | [08-later.md](08-later.md) | Deliberately left out: profile switch, history page, time zone, outbox |

---

## How it fits together

```
dashboard → GET /ai-coach/insights/weekly
              │
              ├─ row for last week exists → return it (Ready / NoData / Pending / Failed)
              │
              └─ no row → WeeklyInsightAggregate.Request(...)  → status Pending
                           save → WeeklyInsightRequestedIntegrationEvent(InsightId)
                           │      (bus adds header x-user-id from ICurrentUserService)
                           ▼
                        RabbitMQ → ai-coach consumer
                           │  scope + restore user from x-user-id
                           ▼
                        WeeklyInsightRequestedIntegrationEventHandler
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
| When generated | **Lazily**: the first `GET` of the week creates the row and fires the event | No scheduler, and no AI calls for users who don't come back |
| Where generated | **In the background**, in a RabbitMQ event handler | The `GET` stays fast; the AI call can take seconds on Ollama |
| Stored | Yes, one row per user per week, unique `(user_id, week_start)` | The AI runs once a week per user; two tabs at once can't make two rows |
| No data | Stored as `NoData` | Stats get checked once a week, not on every visit |
| AI fails | `Failed`, retried on the next `GET`, at most 3 attempts | A broken model or JSON doesn't block the user forever, and doesn't loop |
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
