using StrictId;

namespace AiCoach.Domain.ValueObjects;

/// <summary>
/// How one habit went in an insight's period. The model writes from these numbers, and they are
/// saved with the insight (<see cref="Entities.InsightHabitEntity"/>), so its details still match
/// the text after the habit changes.
/// </summary>
public sealed record HabitFact(
    Id HabitId,
    string Name,
    int Planned, // how many times it was due; 0 = no plan for the period (monthly habits)
    int Done, // completed days
    int DoneBefore, // completed days in the period before
    DayOfWeek? BestDay, // weekday with the most entries; null when there are none, or a tie
    IReadOnlyList<DayOfWeek> LoggedDays // weekdays with at least one entry
);
