using StrictId;

namespace AiCoach.Application.Insights;

public sealed record HabitFact(
    Id HabitId,
    string Name,
    int Planned, // how many times it was due; 0 = no plan for the period (monthly habits)
    int Done, // completed days
    int DoneBefore, // completed days in the period before
    DayOfWeek? BestDay // weekday with the most entries; null when there are none, or a tie
);

public sealed record InsightFacts(InsightPeriodRange Range, IReadOnlyList<HabitFact> Habits);
