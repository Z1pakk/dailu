using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using SharedKernel.User;

namespace Dailu.Infrastructure.User;

public class CurrentUserService(
    IHttpContextAccessor httpAccessor,
    MessageUserContext messageUserContext
) : ICurrentUserService
{
    public Guid UserId =>
        TryGetUserId() ?? throw new InvalidOperationException("There is no current user.");

    public ClaimsPrincipal? User => httpAccessor.HttpContext?.User;

    public Guid? TryGetUserId()
    {
        // set by hand for this scope; must win, or a user scope opened during a request
        // would silently run as the request's user
        if (messageUserContext.UserId is { } scopeUserId)
        {
            return scopeUserId;
        }

        var claimValue = User?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(claimValue))
        {
            return null;
        }

        if (!Guid.TryParse(claimValue, out var guid))
        {
            throw new UnauthorizedAccessException(
                $"Claim {ClaimTypes.NameIdentifier} is not a valid GUID."
            );
        }

        return guid;
    }
}
