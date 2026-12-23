using StrictId;

namespace AiCoach.Domain.ValueObjects;

/// <summary>
/// How one habit went in an insight's period: the numbers the model writes from. Most of them are
/// saved with the insight (<see cref="Entities.InsightHabitEntity"/>).
/// </summary>
public sealed record HabitFact(
    Id HabitId,
    string Name,
    int Planned, // how many times it was due; 0 = no plan for the period (monthly habits)
    int Done, // completed days; with a target, only days that reached it
    int DoneBefore, // completed days in the period before
    DayOfWeek? BestDay, // weekday with the most entries; null when there are none, or a tie
    IReadOnlyList<DayOfWeek> LoggedDays, // weekdays with at least one entry
    int Target, // what a day must add up to; 0 = any entry completes the day
    string Unit, // of the target: "steps", "km"
    long Total, // sum of the entry values
    long HighestDay // the highest sum of one day
);
