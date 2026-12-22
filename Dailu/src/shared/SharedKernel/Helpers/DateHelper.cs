namespace SharedKernel.Helpers;

public static class DateHelper
{
    /// <summary>
    /// Noon UTC of the date. Use it to stamp a value that has a date but no time, such as a daily
    /// total: noon UTC falls on that same calendar day in every time zone from UTC-11 to UTC+11.
    /// </summary>
    public static DateTime ToNoonUtc(DateOnly date) =>
        date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);

    /// <summary>
    /// How far a time sent by a client (or a provider) may be ahead of the server's clock and
    /// still count as "now". Clocks are never exactly in sync: a "just now" check-off from the
    /// browser can be a few seconds ahead of the server.
    /// </summary>
    public static readonly TimeSpan AllowedClockSkew = TimeSpan.FromMinutes(5);

    /// <summary>True when <paramref name="utc"/> is later than now plus <see cref="AllowedClockSkew"/>.</summary>
    public static bool IsInFuture(DateTime utc, DateTime utcNow) => utc > utcNow + AllowedClockSkew;

    /// <inheritdoc cref="IsInFuture(DateTime, DateTime)"/>
    public static bool IsInFuture(DateTime utc) => IsInFuture(utc, DateTime.UtcNow);
}
