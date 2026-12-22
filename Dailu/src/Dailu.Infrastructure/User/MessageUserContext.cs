using SharedKernel.User;

namespace Dailu.Infrastructure.User;

/// <summary>
/// The user that work outside a request is done for. Scoped: the RabbitMQ consumer fills it once
/// per message, a worker once per user, both through <c>CreateUserScope</c>.
/// <see cref="CurrentUserService"/> prefers it to the HTTP user.
/// </summary>
public sealed class MessageUserContext : IBackgroundUserContext
{
    public Guid? UserId { get; set; }
}
