namespace SharedKernel.Helpers;

public static class DateHelper
{
    /// <summary>
    /// Noon UTC of the date. Use it to stamp a value that has a date but no time, such as a daily
    /// total: noon UTC falls on that same calendar day in every time zone from UTC-11 to UTC+11.
    /// </summary>
    public static DateTime ToNoonUtc(DateOnly date) =>
        date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
}
