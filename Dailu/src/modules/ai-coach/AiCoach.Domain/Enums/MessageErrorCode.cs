namespace AiCoach.Domain.Enums;

public enum MessageErrorCode
{
    None = 0,
    ProviderUnavailable = 1,
    RateLimited = 2,
    ContentFiltered = 3,
    Blocked = 4,

    Unknown = 99,
}
