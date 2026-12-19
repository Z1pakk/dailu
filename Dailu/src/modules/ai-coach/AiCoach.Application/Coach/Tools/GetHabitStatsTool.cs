using System.ComponentModel;
using AiCoach.Application.IntegratedServices;
using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach.Tools;

public sealed class GetHabitStatsTool(IHabitEntryLookupService entries, ToolArgs args) : ICoachTool
{
    public const string Name = "get_habit_stats";

    public AITool Create() =>
        AIFunctionFactory.Create(
            RunAsync,
            Name,
            "Aggregated stats (entry count, days with entries, total value, entries per weekday) for a date range. Use for questions about consistency, progress or trends."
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

        return await entries.GetStatsAsync(range.Value.FromUtc, range.Value.ToUtc, id.Value, ct);
    }
}
