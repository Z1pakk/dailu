using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using SharedKernel.ResultPattern;

namespace HabitUser.GoogleHealth.Services;

/// <param name="RefreshedConfig">
/// The config to save when the poll changed it (new tokens or a new step total); otherwise null.
/// </param>
public sealed record GoogleHealthPollResult(
    Result Result,
    GoogleHealthIntegrationConfig? RefreshedConfig = null,
    int ActivitiesCount = 0
);
