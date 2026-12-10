namespace HabitUser.Domain.ValueObjects.IntegrationConfigs;

public sealed record GoogleHealthIntegrationConfig(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    GoogleHealthStepsSnapshot? LastSteps = null
) : IntegrationConfig;

/// <summary>The newest day's step total seen so far, used to tell if a later sync found more.</summary>
public sealed record GoogleHealthStepsSnapshot(DateOnly Date, long StepCount);
