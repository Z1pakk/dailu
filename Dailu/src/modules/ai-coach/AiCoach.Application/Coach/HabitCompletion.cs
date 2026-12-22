using AiCoach.Application.IntegratedServices;

namespace AiCoach.Application.Coach;

/// <summary>
/// Same rule as the app: a binary habit is done on any day with an entry; a measurable one only
/// when the day's values add up to its target. Below it the day is "in progress".
/// </summary>
public static class HabitCompletion
{
    /// <summary>What a day must add up to, or 0 when any entry completes the day.</summary>
    public static int DailyTarget(CoachHabit? habit)
    {
        if (habit is not null && habit.Type == "Measurable" && habit.TargetValue > 0)
        {
            return habit.TargetValue;
        }

        return 0;
    }

    public static int CountCompletedDays(CoachEntryStats stats, CoachHabit? habit)
    {
        var target = DailyTarget(habit);
        if (target == 0)
        {
            return stats.DaysWithEntries;
        }

        return stats.DayTotals.Count(total => total >= target);
    }
}
