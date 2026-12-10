using System.Text.Json;
using HabitUser.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HabitUser.Infrastructure.Database.ValueConverters;

internal sealed class IntegrationSyncActivitiesConverter()
    : ValueConverter<IReadOnlyList<IntegrationSyncActivity>, string>(
        v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
        v =>
            JsonSerializer.Deserialize<List<IntegrationSyncActivity>>(v, JsonSerializerOptions.Web)
            ?? new List<IntegrationSyncActivity>()
    );

internal sealed class IntegrationSyncActivitiesComparer()
    : ValueComparer<IReadOnlyList<IntegrationSyncActivity>>(
        (a, b) => ReferenceEquals(a, b) || a != null && b != null && a.SequenceEqual(b),
        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
        v => v.ToList()
    );
