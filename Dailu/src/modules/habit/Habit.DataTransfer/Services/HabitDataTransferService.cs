using Habit.Application.Persistence;
using Habit.DataTransfer.Enums;
using Habit.DataTransfer.Models;
using Habit.Domain.Entities;
using Habit.Domain.Extensions;
using Microsoft.EntityFrameworkCore;
using SharedKernel.User;
using StrictId;

namespace Habit.DataTransfer.Services;

public interface IHabitDataTransferService
{
    Task<Dictionary<Id<HabitModel>, HabitModel>> GetByIdsAsync(
        IEnumerable<Id<HabitModel>> ids,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<HabitModel>> GetAllForCurrentUserAsync(
        bool includeArchived,
        CancellationToken ct
    );
}

public class HabitDataTransferService(
    IHabitDbContext dbContext,
    ICurrentUserService currentUserService
) : IHabitDataTransferService
{
    public async Task<Dictionary<Id<HabitModel>, HabitModel>> GetByIdsAsync(
        IEnumerable<Id<HabitModel>> ids,
        CancellationToken cancellationToken = default
    )
    {
        var uniqueHabitIds = ids.Select(id => new Id<HabitEntity>(id.Value)).ToHashSet();

        var habits = await dbContext
            .Habits.AsNoTracking()
            .Where(h => uniqueHabitIds.Contains(h.Id) && h.UserId == currentUserService.UserId)
            .Select(h => new HabitModel
            {
                Id = new Id<HabitModel>(h.Id.Value),
                Name = h.Name,
                Type = (HabitType)h.Type,
            })
            .ToDictionaryAsync(h => h.Id, cancellationToken);

        return habits;
    }

    public async Task<IReadOnlyList<HabitModel>> GetAllForCurrentUserAsync(
        bool includeArchived,
        CancellationToken ct
    )
    {
        // Frequency and Target are owned types (OwnsOne): EF reads their columns from the
        // habits table, so selecting h.Frequency.Type etc. is plain column access in SQL.
        var rows = await dbContext
            .Habits.AsNoTracking()
            .Where(h => h.UserId == currentUserService.UserId)
            .Where(h => includeArchived || !h.IsArchived)
            .OrderBy(h => h.Name)
            .Select(h => new
            {
                h.Id,
                h.Name,
                h.Type,
                h.Status,
                h.IsArchived,
                h.CreatedAtUtc,
                TargetValue = h.Target.Value,
                TargetUnit = h.Target.Unit,
                FrequencyType = h.Frequency.Type,
                h.Frequency.TimesPerPeriod,
                h.Frequency.WeekDays,
            })
            .ToListAsync(ct);

        // flattening happens in memory: ToDaysOfWeek() and ToString() can't be translated to SQL
        return rows.Select(r => new HabitModel
            {
                Id = new Id<HabitModel>(r.Id.Value),
                Name = r.Name,
                Type = (HabitType)r.Type,
                Status = r.Status.ToString(),
                IsArchived = r.IsArchived,
                CreatedAtUtc = r.CreatedAtUtc,
                Target = new HabitTargetModel(r.TargetValue, r.TargetUnit),
                Frequency = new HabitFrequencyModel(
                    r.FrequencyType.ToString(),
                    r.TimesPerPeriod,
                    r.WeekDays.ToDaysOfWeek() // Habit.Domain.Extensions; None → empty list
                ),
            })
            .ToList();
    }
}
