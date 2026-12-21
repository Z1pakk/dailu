using System.ComponentModel;
using AiCoach.Application.IntegratedServices;
using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach.Tools;

public sealed class GetHabitStatsTool(
    IHabitEntryLookupService entries,
    IHabitLookupService habits,
    ToolArgs args
) : ICoachTool
{
    public const string Name = "get_habit_stats";

    public AITool Create() =>
        AIFunctionFactory.Create(
            RunAsync,
            Name,
            "Aggregated stats for a date range: entry count, days completed (for measurable habits only days "
                + "whose total reached the target), days below target, total value, entries per weekday. "
                + "Use for questions about consistency, progress or trends."
        );

    private async Task<object> RunAsync(
        [Description("Start date, inclusive, format yyyy-MM-dd")] string fromDate,
        [Description("End date, inclusive, format yyyy-MM-dd")] string toDate,
        [Description($"Optional habit id from {GetHabitsTool.Name}; omit for all habits")]
            string? habitId,
        CancellationToken ct
    )
    {
        var range = args.ParseRange(fromDate, toDate);
        if (range.IsFailure)
        {
            return new { error = range.Error };
        }

        var id = ToolArgs.ParseHabitId(habitId);
        if (id.IsFailure)
        {
            return new { error = id.Error };
        }

        var stats = await entries.GetStatsAsync(range.Value.FromUtc, range.Value.ToUtc, id.Value, ct);
        var habitById = (await habits.GetAllAsync(ct)).ToDictionary(h => h.Id);

        return stats.Select(s => ToResult(s, habitById.GetValueOrDefault(s.HabitId))).ToList();
    }

    // Same rule as the app: a binary habit is done on any day with an entry; a measurable one
    // only when the day's values add up to its target. Below it the day is "in progress".
    private static object ToResult(CoachEntryStats stats, CoachHabit? habit)
    {
        var target = 0;
        if (habit is not null && habit.Type == "Measurable" && habit.TargetValue > 0)
        {
            target = habit.TargetValue;
        }

        var daysCompleted = stats.DaysWithEntries;
        string? targetLabel = null;
        if (target > 0)
        {
            daysCompleted = stats.DayTotals.Count(total => total >= target);
            targetLabel = $"{target} {habit!.TargetUnit}".Trim();
        }

        return new
        {
            stats.HabitId,
            stats.EntryCount,
            DaysCompleted = daysCompleted,
            DaysBelowTarget = stats.DaysWithEntries - daysCompleted,
            Target = targetLabel,
            stats.TotalValue,
            stats.EntriesByWeekday,
            stats.FirstEntryUtc,
            stats.LastEntryUtc,
        };
    }
}
