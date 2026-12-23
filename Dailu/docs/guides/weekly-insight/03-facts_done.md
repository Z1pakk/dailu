# ✓ Phase 3: the facts builder

Goal: turn last week's raw stats into a short list of numbers per habit. The model gets
**facts, not rows**. A small local model is bad at counting, but fine at writing a sentence
about numbers it's given.

Plain C#, no AI and no database, so it's easy to test.

---

## Step 3.1: the week maths

`AiCoach.Application/Insights/InsightPeriodRange.cs`, a record with `Period`, `Start` and `End`
(the day after the last one):

- `LastFinished(period, todayUtc)`: for `Weekly`, the Monday to Sunday before the current week;
- `From(period, start)`: rebuilds the range from a stored row;
- `Previous()`: the period right before, for comparison;
- `StartUtc` / `EndUtc`: midnight UTC, `EndUtc` exclusive, for the stats query.

## Step 3.2: the facts records

`AiCoach.Application/Insights/InsightFacts.cs`:

```csharp
public sealed record HabitFact(
    Id HabitId,
    string Name,
    int Planned,        // how many times it was due last week
    int Done,           // completed days last week
    int DoneBefore, // same, the week before
    DayOfWeek? BestDay, // weekday with the most entries; null when none or a tie
    IReadOnlyList<DayOfWeek> LoggedDays, // weekdays with an entry, also below the target
    int Target,         // what a day must add up to; 0 = any entry is enough
    string Unit,
    long Total,         // sum of the values
    long HighestDay     // the highest sum of one day
);

public sealed record InsightFacts(InsightPeriodRange Range, IReadOnlyList<HabitFact> Habits);
```

`HabitFact` lives in `AiCoach.Domain/ValueObjects`, because it is saved with the insight.
`InsightFacts.Totals()` sums up all habits with a plan, so the model never has to.

## Step 3.3: the builder

`AiCoach.Application/Insights/InsightFactsBuilder.cs`. A **static** method that takes data
in and returns facts out. Loading stays in the handler (phase 5):

```csharp
public static InsightFacts Build(
    InsightPeriodRange range,
    IReadOnlyList<CoachHabit> habits,
    IReadOnlyList<CoachEntryStats> lastWeek,
    IReadOnlyList<CoachEntryStats> weekBefore
)
```

Rules:

- Skip archived habits, and habits created after the week ended.
- `Planned`: from `CoachHabit.Frequency`:
  - `Daily` → 7;
  - `Weekly` with `WeekDays` → that count;
  - `Weekly` without days → `TimesPerPeriod`;
  - `Monthly` → leave it out of "planned" (put `0` and let the prompt treat 0 as "no weekly
    plan"). Monthly needs month days, and that's not worth it for one week.
- `Planned` counts only the days since the habit was created.
- `Done`: `HabitCompletion.CountCompletedDays`, shared with `GetHabitStatsTool`: any day with an
  entry for a binary habit, only days that reach the target for a measurable one. 0 when missing.
- `BestDay`: the key with the highest value in `EntriesByWeekday`; null when all are 0, or on a tie
  (the model would build its tip on a coincidence).
- **No habit has any entry last week → return an empty `Habits` list.** The handler turns that
  into `NoData`.
- Order the habits by "most missed" first (`Planned - Done` descending). Every habit
  goes into the prompt, because the insight is about the whole week.

## Step 3.4: unit tests

Pure logic, so test it:

- `InsightPeriodRange.LastFinished` on a Monday, a Wednesday and a Sunday;
- a daily habit with 5 entry days → Planned 7, Done 5;
- a weekly "Mon/Wed/Fri" habit → Planned 3;
- archived habit skipped;
- no entries at all → empty list;
- ordering by most missed.

---

## Verify

Tests green.
