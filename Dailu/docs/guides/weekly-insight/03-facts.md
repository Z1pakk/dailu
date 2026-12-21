# Phase 3: the facts builder

Goal: turn last week's raw stats into a short list of numbers per habit. The model gets
**facts, not rows**. A small local model is bad at counting, but fine at writing a sentence
about numbers it's given.

Plain C#, no AI and no database, so it's easy to test.

---

## Step 3.1: the week maths

`AiCoach.Application/Insights/InsightWeek.cs`, a static helper:

```csharp
public static DateOnly LastFinishedWeekStart(DateOnly todayUtc)
{
    var daysSinceMonday = ((int)todayUtc.DayOfWeek + 6) % 7; // Mon = 0 … Sun = 6
    var thisMonday = todayUtc.AddDays(-daysSinceMonday);
    return thisMonday.AddDays(-7);
}
```

The range for the stats is `[weekStart 00:00 UTC, weekStart + 7 days 00:00 UTC)`. The week
before it is the same, minus 7 days, for comparison.

## Step 3.2: the facts records

`AiCoach.Application/Insights/WeeklyFacts.cs`:

```csharp
public sealed record WeeklyHabitFact(
    Id HabitId,
    string Name,
    int Planned,        // how many times it was due last week
    int Done,           // days with an entry last week
    int DoneWeekBefore, // same, the week before
    DayOfWeek? BestDay  // weekday with the most entries; null when none
);

public sealed record WeeklyFacts(DateOnly WeekStart, IReadOnlyList<WeeklyHabitFact> Habits);
```

## Step 3.3: the builder

`AiCoach.Application/Insights/WeeklyFactsBuilder.cs`. A **static** method that takes data
in and returns facts out. Loading stays in the handler (phase 5):

```csharp
public static WeeklyFacts Build(
    DateOnly weekStart,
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
- `Done`: `DaysWithEntries` from `lastWeek` for that habit; 0 when missing.
- `BestDay`: the key with the highest value in `EntriesByWeekday`; null when all are 0.
- **No habit has any entry last week → return an empty `Habits` list.** The handler turns that
  into `NoData`.
- Order the habits by "most missed" first (`Planned - Done` descending). The prompt then sees
  the most useful ones first, and you can cut to the top 8 to keep the prompt small.

## Step 3.4: unit tests

Pure logic, so test it:

- `LastFinishedWeekStart` on a Monday, a Wednesday and a Sunday;
- a daily habit with 5 entry days → Planned 7, Done 5;
- a weekly "Mon/Wed/Fri" habit → Planned 3;
- archived habit skipped;
- no entries at all → empty list;
- ordering by most missed.

---

## Verify

Tests green.
