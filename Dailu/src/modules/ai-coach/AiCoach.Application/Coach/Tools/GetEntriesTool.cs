using System.ComponentModel;
using AiCoach.Application.IntegratedServices;
using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach.Tools;

public sealed class GetEntriesTool(IHabitEntryLookupService entries, ToolArgs args) : ICoachTool
{
    public const string Name = "get_entries";
    private const int MaxEntries = 50;

    public AITool Create() =>
        AIFunctionFactory.Create(
            RunAsync,
            Name,
            $"Individual entries (date, value, notes) in a date range, newest first, max {MaxEntries}. Use when details or notes of specific days matter."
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

        return await entries.GetEntriesAsync(
            range.Value.FromUtc,
            range.Value.ToUtc,
            id.Value,
            MaxEntries,
            ct
        );
    }
}
