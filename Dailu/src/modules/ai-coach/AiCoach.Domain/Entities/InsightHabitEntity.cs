using StrictId;

namespace AiCoach.Domain.Entities;

/// <summary>
/// How one habit went in an insight's period, copied when the insight was written: a later change
/// to the habit doesn't change it. See <see cref="ValueObjects.HabitFact"/> for the numbers.
/// </summary>
public class InsightHabitEntity : BaseEntity<Id<InsightHabitEntity>>
{
    public const int TextMaxLength = 400;

    public required Id<InsightEntity> InsightId { get; set; }
    public required Id HabitId { get; set; } // no FK: habits belong to another module
    public required string Name { get; set; }
    public int Planned { get; set; }
    public int Done { get; set; }
    public int DoneBefore { get; set; }
    public DayOfWeek? BestDay { get; set; }
    public List<DayOfWeek> LoggedDays { get; set; } = [];
    public string? Text { get; set; } // what the AI wrote about it; null when it left the habit out
}
