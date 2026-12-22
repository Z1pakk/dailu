using HabitEntry.Application.Persistence;
using HabitEntry.DataTransfer.Models;
using HabitEntry.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SharedKernel.User;
using StrictId;

namespace HabitEntry.DataTransfer.Services;

public interface IHabitEntryDataTransferService
{
    // entries in a date range, newest first, capped
    Task<IReadOnlyList<HabitEntryModel>> GetEntriesAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        int take,
        CancellationToken ct
    );

    // per-habit aggregates computed in SQL, not in memory
    Task<IReadOnlyList<HabitEntryStatsModel>> GetStatsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        CancellationToken ct
    );

    // every user with an entry in the range; for background jobs, never for a user's request
    Task<IReadOnlyList<Guid>> GetActiveUserIdsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct
    );
}

public sealed class HabitEntryDataTransferService(
    IHabitEntryDbContext dbContext,
    ICurrentUserService currentUserService
) : IHabitEntryDataTransferService
{
    private const int MaxTake = 50;

    public async Task<IReadOnlyList<HabitEntryModel>> GetEntriesAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        int take,
        CancellationToken ct
    )
    {
        var rows = await Scope(fromUtc, toUtc, habitId)
            .OrderByDescending(e => e.CompletedAtUtc)
            .Take(Math.Clamp(take, 1, MaxTake)) // the cap lives here too, not only in CoachTools
            .Select(e => new
            {
                e.Id,
                e.HabitId,
                e.Value,
                e.Notes,
                e.CompletedAtUtc,
                e.Source,
            })
            .ToListAsync(ct);

        return rows.Select(r => new HabitEntryModel(
                new Id<HabitEntryModel>(r.Id.Value),
                r.HabitId,
                r.Value,
                r.Notes,
                r.CompletedAtUtc,
                r.Source.ToString()
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<HabitEntryStatsModel>> GetStatsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        Id? habitId,
        CancellationToken ct
    )
    {
        // SQL: GROUP BY habit, day → at most 366 small rows per habit, never the raw entries
        var days = await Scope(fromUtc, toUtc, habitId)
            .GroupBy(e => new { e.HabitId, Day = e.CompletedAtUtc.Date })
            .Select(g => new
            {
                g.Key.HabitId,
                g.Key.Day,
                Count = g.Count(),
                Total = g.Sum(e => (long)e.Value),
                First = g.Min(e => e.CompletedAtUtc),
                Last = g.Max(e => e.CompletedAtUtc),
            })
            .ToListAsync(ct);

        // memory: fold the per-day rows into one stats row per habit
        return days.GroupBy(d => d.HabitId)
            .Select(h => new HabitEntryStatsModel(
                HabitId: h.Key,
                EntryCount: h.Sum(d => d.Count),
                DaysWithEntries: h.Count(), // one row per day already
                TotalValue: h.Sum(d => d.Total),
                EntriesByWeekday: h.GroupBy(d => d.Day.DayOfWeek)
                    .ToDictionary(g => g.Key, g => g.Sum(d => d.Count)),
                FirstEntryUtc: h.Min(d => d.First),
                LastEntryUtc: h.Max(d => d.Last),
                DayTotals: h.Select(d => d.Total).ToList()
            ))
            .ToList();
    }

    // on purpose without the user filter: it returns ids only, no user's data
    public async Task<IReadOnlyList<Guid>> GetActiveUserIdsAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct
    ) =>
        await dbContext
            .HabitEntries.AsNoTracking()
            .Where(e => !e.IsArchived)
            .Where(e => e.CompletedAtUtc >= fromUtc && e.CompletedAtUtc < toUtc)
            .Select(e => e.UserId)
            .Distinct()
            .ToListAsync(ct);

    // the one place the user filter lives, so no method that reads entries can forget it
    private IQueryable<HabitEntryEntity> Scope(DateTime fromUtc, DateTime toUtc, Id? habitId)
    {
        var query = dbContext
            .HabitEntries.AsNoTracking()
            .Where(e => e.UserId == currentUserService.UserId)
            .Where(e => !e.IsArchived)
            .Where(e => e.CompletedAtUtc >= fromUtc && e.CompletedAtUtc < toUtc); // to = exclusive

        if (habitId is { } id)
        {
            query = query.Where(e => e.HabitId == id);
        }

        return query;
    }
}
