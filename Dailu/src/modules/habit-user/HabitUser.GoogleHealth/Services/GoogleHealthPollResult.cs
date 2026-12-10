using Dailu.Events.IntegrationEvents;
using HabitUser.Domain.ValueObjects.IntegrationConfigs;
using SharedKernel.ResultPattern;

namespace HabitUser.GoogleHealth.Services;

/// <param name="RefreshedConfig">
/// The config to save when the poll changed it (new tokens or a new step total); otherwise null.
/// </param>
/// <param name="Activities">New activity only: unchanged step totals are left out.</param>
public sealed record GoogleHealthPollResult(
    Result Result,
    GoogleHealthIntegrationConfig? RefreshedConfig = null,
    IReadOnlyList<IntegrationActivityItem>? Activities = null
);
