using StrictId;

namespace Search.Application.IntegrationServices;

public interface IHabitLookupService
{
    // habit id → name. Only the current user's habits; ids that don't exist
    // or belong to someone else are simply missing from the result.
    Task<IReadOnlyDictionary<Id, string>> GetNamesAsync(
        IEnumerable<Id> habitIds,
        CancellationToken ct = default
    );
}
