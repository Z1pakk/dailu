using AiCoach.Application.Coach;
using AiCoach.Application.IntegratedServices;
using AiCoach.Domain.ValueObjects;
using StrictId;

namespace AiCoach.Application.Insights;

/// <summary>
/// Turns a period's raw stats into a few numbers per habit. The model gets facts, not rows:
/// small models count badly but write fine about numbers they are given.
/// </summary>
public static class InsightFactsBuilder
{
    /// <summary>No habits in the result = nothing was logged in that period.</summary>
    public static InsightFacts Build(
        InsightPeriodRange range,
        IReadOnlyList<CoachHabit> habits,
        IReadOnlyList<CoachEntryStats> current,
        IReadOnlyList<CoachEntryStats> previous
    )
    {
        var currentById = current.ToDictionary(s => s.HabitId);
        var previousById = previous.ToDictionary(s => s.HabitId);

        var active = habits
            .Where(h => !h.IsArchived && DateOnly.FromDateTime(h.CreatedAtUtc) < range.End)
            .ToList();

        if (!active.Any(h => currentById.ContainsKey(h.Id)))
        {
            return new InsightFacts(range, []);
        }

        var facts = active
            .Select(h =>
            {
                var stats = currentById.GetValueOrDefault(h.Id);
                return new HabitFact(
                    h.Id,
                    h.Name,
                    Planned(h, range),
                    Done(h, currentById),
                    Done(h, previousById),
                    BestDay(stats),
                    LoggedDays(stats),
                    HabitCompletion.DailyTarget(h),
                    h.TargetUnit,
                    stats?.TotalValue ?? 0,
                    stats?.DayTotals.DefaultIfEmpty().Max() ?? 0
                );
            })
            .OrderByDescending(f => f.Planned - f.Done) // most missed first
            .ToList();

        return new InsightFacts(range, facts);
    }

    private static int Planned(CoachHabit habit, InsightPeriodRange range)
    {
        // a habit created on Friday wasn't missed on Monday
        var created = DateOnly.FromDateTime(habit.CreatedAtUtc);
        var days = Enumerable
            .Range(0, range.End.DayNumber - range.Start.DayNumber)
            .Select(range.Start.AddDays)
            .Where(day => day >= created)
            .ToList();

        return habit.Frequency switch
        {
            "Daily" => days.Count,
            "Weekly" when habit.WeekDays.Count > 0 => days.Count(d =>
                habit.WeekDays.Contains(d.DayOfWeek)
            ),
            "Weekly" => Math.Min(habit.TimesPerPeriod, days.Count),
            _ => 0,
        };
    }

    private static int Done(CoachHabit habit, Dictionary<Id, CoachEntryStats> statsById)
    {
        if (!statsById.TryGetValue(habit.Id, out var stats))
        {
            return 0;
        }

        return HabitCompletion.CountCompletedDays(stats, habit);
    }

    private static IReadOnlyList<DayOfWeek> LoggedDays(CoachEntryStats? stats)
    {
        if (stats is null)
        {
            return [];
        }

        return stats.EntriesByWeekday.Where(d => d.Value > 0).Select(d => d.Key).ToList();
    }

    // a tie is no best day: the model would build its tip on a coincidence
    private static DayOfWeek? BestDay(CoachEntryStats? stats)
    {
        if (stats is null || stats.EntriesByWeekday.Count == 0)
        {
            return null;
        }

        var most = stats.EntriesByWeekday.Values.Max();
        var best = stats.EntriesByWeekday.Where(d => d.Value == most).ToList();
        if (most == 0 || best.Count > 1)
        {
            return null;
        }

        return best[0].Key;
    }
}
