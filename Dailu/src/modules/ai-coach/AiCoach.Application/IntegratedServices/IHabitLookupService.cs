using StrictId;

namespace AiCoach.Application.IntegratedServices;

public sealed record CoachHabit(
    Id Id, // the id the model passes back to the other tools
    string Name,
    string Type,
    int TargetValue,
    string TargetUnit,
    string Frequency, // "Daily" | "Weekly" | "Monthly"
    int TimesPerPeriod,
    IReadOnlyList<DayOfWeek> WeekDays, // empty = any days
    string? Status,
    bool IsArchived,
    DateTime CreatedAtUtc
);

public interface IHabitLookupService
{
    Task<IReadOnlyList<CoachHabit>> GetAllAsync(CancellationToken ct);
}
