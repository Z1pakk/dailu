using System.Security.Claims;

namespace SharedKernel.User;

public interface ICurrentUserService
{
    /// <summary>The current user. Throws when there is none; use <see cref="TryGetUserId"/> then.</summary>
    Guid UserId { get; }

    /// <summary>The current user, or null when there is none (background work, login).</summary>
    Guid? TryGetUserId();

    ClaimsPrincipal? User { get; }
}
