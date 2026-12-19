using AiCoach.Application.IntegratedServices;
using Habit.DataTransfer.Services;
using StrictId;

namespace AiCoach.Integrations.Habits;

public sealed class HabitLookupService(IHabitDataTransferService habits) : IHabitLookupService
{
    public async Task<IReadOnlyList<CoachHabit>> GetAllAsync(CancellationToken ct)
    {
        // archived habits included: "how did I do with X last year" can be about one of them
        var all = await habits.GetAllForCurrentUserAsync(includeArchived: true, ct);

        return all.Select(h => new CoachHabit(
                new Id(h.Id.Value), // Id<HabitModel> → plain Id
                h.Name,
                h.Type.ToString(),
                h.Target?.Value ?? 0,
                h.Target?.Unit ?? string.Empty,
                h.Frequency?.Type ?? string.Empty,
                h.Frequency?.TimesPerPeriod ?? 0,
                h.Frequency?.WeekDays ?? [],
                h.Status,
                h.IsArchived,
                h.CreatedAtUtc
            ))
            .ToList();
    }
}
