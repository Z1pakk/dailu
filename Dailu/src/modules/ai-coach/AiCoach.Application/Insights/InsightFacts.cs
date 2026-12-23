using AiCoach.Domain.ValueObjects;

namespace AiCoach.Application.Insights;

/// <summary>The whole period in a few numbers. Only habits with a plan count.</summary>
public sealed record InsightTotals(
    int Habits,
    int Planned,
    int Done, // capped per habit: extra days of one don't hide missed days of another
    int FullyDone, // habits that met their plan
    int Improved, // more completed days than the period before
    int Dropped // fewer
);

public sealed record InsightFacts(InsightPeriodRange Range, IReadOnlyList<HabitFact> Habits)
{
    public InsightTotals Totals()
    {
        var planned = Habits.Where(h => h.Planned > 0).ToList();

        return new InsightTotals(
            planned.Count,
            planned.Sum(h => h.Planned),
            planned.Sum(h => Math.Min(h.Done, h.Planned)),
            planned.Count(h => h.Done >= h.Planned),
            planned.Count(h => h.Done > h.DoneBefore),
            planned.Count(h => h.Done < h.DoneBefore)
        );
    }
}
