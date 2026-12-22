namespace AiCoach.Application.Insights;

/// <summary>When the background job may write the insights of a finished period.</summary>
public static class InsightSchedule
{
    /// <summary>
    /// Weekly: Monday 06:00 UTC. The hours after midnight give Strava, Google Health and GitHub
    /// time to deliver Sunday's activities.
    /// </summary>
    public static readonly TimeSpan DelayAfterPeriodEnd = TimeSpan.FromHours(6);

    public static bool IsDue(InsightPeriodRange finished, DateTime nowUtc) =>
        nowUtc >= finished.EndUtc + DelayAfterPeriodEnd;
}
