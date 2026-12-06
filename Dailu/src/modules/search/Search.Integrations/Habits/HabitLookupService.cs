using Habit.DataTransfer.Models;
using Habit.DataTransfer.Services;
using Search.Application.IntegrationServices;
using StrictId;

namespace Search.Integrations.Habits;

internal sealed class HabitLookupService(IHabitDataTransferService habits) : IHabitLookupService
{
    public async Task<IReadOnlyDictionary<Id, string>> GetNamesAsync(
        IEnumerable<Id> habitIds,
        CancellationToken ct = default
    )
    {
        var ids = habitIds.Select(id => new Id<HabitModel>(id.Value)).ToList();

        // results with no note hits: skip the cross-module call entirely
        if (ids.Count == 0)
        {
            return new Dictionary<Id, string>();
        }

        // already filtered to the current user inside Habit.DataTransfer
        var found = await habits.GetByIdsAsync(ids, ct);

        return found.ToDictionary(kvp => new Id(kvp.Key.Value), kvp => kvp.Value.Name);
    }
}
