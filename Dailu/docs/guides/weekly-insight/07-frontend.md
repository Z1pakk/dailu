# Phase 7: frontend

Goal: the dashboard's `ai-insights-card` shows the real weekly insight, and updates by itself
while it's being written.

Files:

- `src/frontend/Dailu.ClientApp/src/app/modules/ai-coach/api/ai-coach.api.ts`: add the call;
- `src/frontend/Dailu.ClientApp/src/app/modules/dashboard/pages/dashboard/ui/ai-insights-card/`:
  the card.

---

## Step 7.1: model and enum

Next to the other ai-coach enums and models:

- `enums/weekly-insight-status.enum.ts`: `Pending`, `Ready`, `NoData`, `Failed`, the same
  values as the backend enum;
- `models/weekly-insight.model.ts`: `weekStart`, `status`, `title`, `body`, `habitId`.

## Step 7.2: the API call

In `ai-coach.api.ts`: `getWeeklyInsight(): Observable<WeeklyInsight>` →
`GET /ai-coach/insights/weekly`.

## Step 7.3: the service with polling

`modules/ai-coach/services/weekly-insight.service.ts` (`@Injectable({ providedIn: 'root' })`):

- a signal `insight` and a signal `state`: `'loading' | 'pending' | 'ready' | 'empty' | 'failed'`;
- `load()`: call the API. While the status is `Pending`, call again every **3 s**. Stop after
  **20 tries** (~1 min) and set `failed`.
- Use RxJS for the loop (`timer(0, 3000)` + `switchMap` + `takeWhile(status === Pending, true)`
  + `take(20)`), and `takeUntilDestroyed` / `DestroyRef` so leaving the dashboard stops it.

Write `weekly-insight.service.spec.ts`: Ready first try → one call; Pending then Ready → stops
after Ready; always Pending → `failed` after 20 (use fake timers).

## Step 7.4: the card

`ai-insights-card.ts`: inject the service, call `load()` once, read the signals. Remove the
"PLACEHOLDER" comment.

`ai-insights-card.html`, one `@switch` on the state:

| State | Shows |
|---|---|
| `loading` / `pending` | skeleton lines; for pending, small text "Writing your weekly insight…" |
| `ready` | title + body from the data |
| `empty` | "Log your habits this week to get your first insight." |
| `failed` | "Couldn't write this week's insight. Try again later." |

Buttons:

- **Open habit**: enabled only when `habitId` is set; goes to that habit.
- **All insights →**: stays disabled with "Coming soon" (see [08-later.md](08-later.md)).

No component spec (services only).

---

## Verify

1. `npm run build` and lint pass, and the service spec is green.
2. Delete your row in the DB, open the dashboard: skeleton → "Writing…" → the insight, without a
   reload.
3. Reload → the insight shows at once, and the network tab shows one request.
4. "Open habit" opens the right habit.
5. A test user with no entries sees the empty text.
