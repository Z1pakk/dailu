using HabitUser.Application.Persistence;
using HabitUser.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using SharedKernel.CQRS;

namespace HabitUser.Application.Features.Integration;

/// <summary>Every user who connected the provider. For the polling workers only.</summary>
public sealed record GetIntegrationUserIdsQuery(IntegrationProvider Provider)
    : IQuery<IReadOnlyList<Guid>>;

public sealed class GetIntegrationUserIdsQueryHandler(IHabitUserDbContext dbContext)
    : IQueryHandler<GetIntegrationUserIdsQuery, IReadOnlyList<Guid>>
{
    public async ValueTask<IReadOnlyList<Guid>> Handle(
        GetIntegrationUserIdsQuery request,
        CancellationToken cancellationToken
    ) =>
        await dbContext
            .IntegrationConfigs.AsNoTracking()
            .Where(c => c.Provider == request.Provider)
            .Select(c => c.HabitUser.IdentityUserId)
            .ToListAsync(cancellationToken);
}
