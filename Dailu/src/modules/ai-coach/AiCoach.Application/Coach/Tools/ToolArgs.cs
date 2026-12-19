using System.Globalization;
using SharedKernel.ResultPattern;
using StrictId;

namespace AiCoach.Application.Coach.Tools;

// Argument checks shared by the tools, so the model learns one format that works everywhere.
public sealed class ToolArgs(TimeProvider time)
{
    public const int MaxRangeDays = 366;
    public const string DateFormat = "yyyy-MM-dd";

    // Success: FromUtc = fromDate 00:00 UTC, ToUtc = the day AFTER toDate 00:00 UTC (exclusive end).
    // Failure: a short message the model can act on.
    public Result<DateRange> ParseRange(string fromDate, string toDate)
    {
        if (
            !DateOnly.TryParseExact(
                fromDate,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var fromDay
            )
        )
        {
            return Result<DateRange>.BadRequest($"fromDate '{fromDate}' must be {DateFormat}");
        }

        if (
            !DateOnly.TryParseExact(
                toDate,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var toDay
            )
        )
        {
            return Result<DateRange>.BadRequest($"toDate '{toDate}' must be {DateFormat}");
        }

        if (fromDay > toDay)
        {
            return Result<DateRange>.BadRequest("fromDate must be on or before toDate");
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        if (fromDay > today)
        {
            return Result<DateRange>.BadRequest(
                $"fromDate is in the future; today is {today.ToString(DateFormat, CultureInfo.InvariantCulture)}"
            );
        }

        if (toDay > today)
        {
            toDay = today; // "this week" may end in the future: clamp, don't fail
        }

        var days = toDay.DayNumber - fromDay.DayNumber + 1; // both ends inclusive
        if (days > MaxRangeDays)
        {
            return Result<DateRange>.BadRequest(
                $"the range is {days} days; the maximum is {MaxRangeDays}"
            );
        }

        return Result<DateRange>.Success(
            new DateRange(
                fromDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                toDay.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            )
        );
    }

    // Success with null = "all habits" (the parameter was omitted).
    public static Result<Id?> ParseHabitId(string? habitId)
    {
        if (string.IsNullOrWhiteSpace(habitId))
        {
            return Result<Id?>.Success(null);
        }

        if (Id.TryParse(habitId.Trim(), CultureInfo.InvariantCulture, out var parsed))
        {
            return Result<Id?>.Success(parsed);
        }

        return Result<Id?>.BadRequest(
            $"habitId '{habitId}' is not a valid id; use an id from {GetHabitsTool.Name}"
        );
    }
}

public readonly record struct DateRange(DateTime FromUtc, DateTime ToUtc);
