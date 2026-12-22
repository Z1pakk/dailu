using AiCoach.Domain.Enums;

namespace AiCoach.Application.Insights;

/// <summary>The days one insight covers, in UTC. Weeks run Monday to Sunday.</summary>
public sealed record InsightPeriodRange
{
    private const int DaysInWeek = 7;

    public InsightPeriod Period { get; }

    public DateOnly Start { get; }

    /// <summary>The day after the last one.</summary>
    public DateOnly End { get; }

    private InsightPeriodRange(InsightPeriod period, DateOnly start, DateOnly end)
    {
        Period = period;
        Start = start;
        End = end;
    }

    public DateTime StartUtc => Start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    public DateTime EndUtc => End.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    public static InsightPeriodRange From(InsightPeriod period, DateOnly start) =>
        period switch
        {
            InsightPeriod.Weekly => new(period, start, start.AddDays(DaysInWeek)),
            _ => throw Unknown(period),
        };

    public static InsightPeriodRange LastFinished(InsightPeriod period, DateOnly todayUtc) =>
        period switch
        {
            InsightPeriod.Weekly => From(
                period,
                todayUtc.AddDays(-DaysSinceMonday(todayUtc) - DaysInWeek)
            ),
            _ => throw Unknown(period),
        };

    /// <summary>The same period right before this one, to compare with.</summary>
    public InsightPeriodRange Previous() => LastFinished(Period, Start);

    private static int DaysSinceMonday(DateOnly day) => ((int)day.DayOfWeek + 6) % DaysInWeek; // Mon = 0 … Sun = 6

    private static ArgumentOutOfRangeException Unknown(InsightPeriod period) =>
        new(nameof(period), period, "Unknown insight period.");
}
