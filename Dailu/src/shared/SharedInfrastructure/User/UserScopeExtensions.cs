using Microsoft.Extensions.DependencyInjection;
using SharedKernel.User;

namespace SharedInfrastructure.User;

public static class UserScopeExtensions
{
    /// <summary>
    /// A new DI scope in which <see cref="ICurrentUserService"/> returns the given user. Resolve
    /// services from this scope, not from outside it:
    /// <code>
    /// await using var scope = scopeFactory.CreateUserScope(userId);
    /// var sender = scope.ServiceProvider.GetRequiredService&lt;ISender&gt;();
    /// </code>
    /// Nothing checks that the caller may act as this user, so never pass an id from a request.
    /// </summary>
    public static AsyncServiceScope CreateUserScope(
        this IServiceScopeFactory scopeFactory,
        Guid? userId
    )
    {
        var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IBackgroundUserContext>().UserId = userId;

        return scope;
    }
}
