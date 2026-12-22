namespace SharedKernel.User;

/// <summary>
/// The user set by hand for this DI scope. <see cref="ICurrentUserService"/> returns it before the
/// HTTP user. Don't set it directly: use <c>scopeFactory.CreateUserScope(userId)</c>.
/// </summary>
public interface IBackgroundUserContext
{
    Guid? UserId { get; set; }
}
