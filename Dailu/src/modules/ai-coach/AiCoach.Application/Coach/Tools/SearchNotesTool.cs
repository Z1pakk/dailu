using System.ComponentModel;
using AiCoach.Application.IntegratedServices;
using Microsoft.Extensions.AI;

namespace AiCoach.Application.Coach.Tools;

public sealed class SearchNotesTool(INoteSearchService notes, ToolArgs args) : ICoachTool
{
    public const string Name = "search_notes";
    private const int MaxNoteHits = 10;

    public AITool Create() =>
        AIFunctionFactory.Create(
            RunAsync,
            Name,
            "Semantic search over the user's free-text entry notes. Use for questions about feelings, reasons, obstacles or anything described in words."
        );

    private async Task<object> RunAsync(
        [Description("What to look for, in plain words, e.g. 'feeling tired' or 'knee pain'")]
            string query,
        [Description(
            "Optional start date, inclusive, format yyyy-MM-dd; give both dates or neither"
        )]
            string? fromDate,
        [Description("Optional end date, inclusive, format yyyy-MM-dd; give both dates or neither")]
            string? toDate,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new { error = "query must not be empty" };
        }

        DateRange? range = null;
        if (fromDate is not null || toDate is not null)
        {
            if (fromDate is null || toDate is null)
            {
                return new { error = "give both fromDate and toDate, or neither" };
            }

            var parsed = args.ParseRange(fromDate, toDate);
            if (parsed.IsFailure)
            {
                return new { error = parsed.Error };
            }

            range = parsed.Value;
        }

        return await notes.SearchAsync(query.Trim(), MaxNoteHits, range?.FromUtc, range?.ToUtc, ct);
    }
}
