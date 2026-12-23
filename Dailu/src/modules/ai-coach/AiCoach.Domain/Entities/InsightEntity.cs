using AiCoach.Domain.Enums;
using StrictId;

namespace AiCoach.Domain.Entities;

public class InsightEntity : BaseEntity<Id<InsightEntity>>
{
    public required Guid UserId { get; set; }
    public InsightPeriod Period { get; set; }
    public DateOnly PeriodStart { get; set; } // first day of the period; a Monday when weekly
    public InsightStatus Status { get; set; }
    public string? Title { get; set; } // null until Ready
    public string? Body { get; set; } // null until Ready
    public Id? HabitId { get; set; } // the habit the tip is about; null when it's general
    public int Attempts { get; set; } // failed attempts
    public DateTime RequestedAtUtc { get; set; } // when it last became Pending
    public DateTime? CompletedAtUtc { get; set; } // when it left Pending
    public virtual ICollection<InsightHabitEntity> Habits { get; set; } = []; // the numbers behind the text; empty until Ready
}
