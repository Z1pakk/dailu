using System.Globalization;
using Dailu.Events.IntegrationEvents;
using HabitUser.GoogleHealth.Models;
using HabitUser.UnitTests.GoogleHealth.Fakes;

namespace HabitUser.UnitTests.GoogleHealth.Services;

/// <summary>
/// Google's daily rollup gives step totals per civil (user-local) date, but the server only
/// knows UTC and doesn't store the user's time zone. These tests play a user in a given zone:
/// the stamp sent for a day's total, read back in that zone, must land on that same day and
/// never be in the future.
/// </summary>
public sealed class GoogleHealthStepsServiceTimeZoneTests
{
    // Zones from UTC-11 to UTC+11 (December offsets), with half and quarter hours and DST zones.
    public static TheoryData<string> SupportedZones =>
    [
        "Pacific/Pago_Pago", // -11
        "Pacific/Honolulu", // -10
        "America/Los_Angeles", // -8
        "America/New_York", // -5
        "America/Sao_Paulo", // -3
        "UTC",
        "Europe/London", // 0
        "Europe/Berlin", // +1
        "Europe/Kyiv", // +2
        "Asia/Kolkata", // +5:30
        "Asia/Kathmandu", // +5:45
        "Asia/Tokyo", // +9
        "Australia/Adelaide", // +10:30
        "Australia/Sydney", // +11
    ];

    // Local wall-clock times through the user's day.
    private static readonly TimeOnly[] LocalTimes =
    [
        new(0, 1),
        new(0, 30),
        new(6, 0),
        new(9, 15),
        new(12, 0),
        new(14, 45),
        new(18, 0),
        new(23, 30),
        new(23, 59),
    ];

    private static readonly DateOnly Day = new(2026, 12, 22);

    [Theory]
    [MemberData(nameof(SupportedZones))]
    public void Poll_TodaysTotal_LandsOnTheUsersToday(string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);

        foreach (var time in LocalTimes)
        {
            var utcNow = UtcNow(zone, Day, time);

            var sent = StepsPoll.Run(utcNow, new GoogleHealthStepsModel(Day, 3000)).Single();

            sent.OccurredAtUtc.ShouldBeLessThanOrEqualTo(utcNow, $"{zoneId} at {time}");
            LocalDay(sent, zone).ShouldBe(Day, $"{zoneId} at {time}");
        }
    }

    [Theory]
    [MemberData(nameof(SupportedZones))]
    public void Poll_YesterdaysTotal_StaysOnTheUsersYesterday(string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var yesterday = Day.AddDays(-1);

        foreach (var time in LocalTimes)
        {
            var utcNow = UtcNow(zone, Day, time);

            var sent = StepsPoll.Run(utcNow, new GoogleHealthStepsModel(yesterday, 12000)).Single();

            sent.OccurredAtUtc.ShouldBeLessThanOrEqualTo(utcNow, $"{zoneId} at {time}");
            LocalDay(sent, zone).ShouldBe(yesterday, $"{zoneId} at {time}");
        }
    }

    [Theory]
    [MemberData(nameof(SupportedZones))]
    public void Poll_YesterdayAndTodayTogether_EachKeepsItsOwnDay(string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var yesterday = Day.AddDays(-1);

        foreach (var time in LocalTimes)
        {
            var utcNow = UtcNow(zone, Day, time);

            var sent = StepsPoll.Run(
                utcNow,
                new GoogleHealthStepsModel(yesterday, 12000),
                new GoogleHealthStepsModel(Day, 3000)
            );

            LocalDay(sent.Single(a => a.Value == 12000), zone).ShouldBe(yesterday, $"{zoneId} at {time}");
            LocalDay(sent.Single(a => a.Value == 3000), zone).ShouldBe(Day, $"{zoneId} at {time}");
        }
    }

    [Fact]
    public void Poll_SameUtcMoment_UsersInDifferentZonesGetTheirOwnDay()
    {
        // 10:00 UTC on the 22nd: 02:00 in Los Angeles, midday in Kyiv, evening in Tokyo and
        // Sydney; the 22nd for all of them, at very different points of their day.
        var utcNow = new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc);

        foreach (var zoneId in new[] { "America/Los_Angeles", "Europe/Kyiv", "Asia/Tokyo", "Australia/Sydney" })
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
            var usersToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone));

            var sent = StepsPoll.Run(utcNow, new GoogleHealthStepsModel(usersToday, 5000)).Single();

            sent.OccurredAtUtc.ShouldBeLessThanOrEqualTo(utcNow, zoneId);
            LocalDay(sent, zone).ShouldBe(usersToday, zoneId);
        }
    }

    // Days the clocks change: the day is 23 or 25 hours long. Times avoid the skipped hour.
    [Theory]
    [InlineData("America/New_York", "2026-03-08")] // spring forward
    [InlineData("America/New_York", "2026-11-01")] // fall back
    [InlineData("Europe/Kyiv", "2026-03-29")]
    [InlineData("Europe/Kyiv", "2026-10-25")]
    [InlineData("Europe/London", "2026-03-29")]
    [InlineData("Australia/Sydney", "2026-04-05")]
    [InlineData("Australia/Sydney", "2026-10-04")]
    public void Poll_OnDstChangeDays_StaysOnTheSameLocalDay(string zoneId, string date)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var day = DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        foreach (var time in new TimeOnly[] { new(0, 30), new(4, 0), new(11, 0), new(13, 0), new(23, 30) })
        {
            var utcNow = UtcNow(zone, day, time);

            var sent = StepsPoll.Run(
                utcNow,
                new GoogleHealthStepsModel(day.AddDays(-1), 9000),
                new GoogleHealthStepsModel(day, 1000)
            );

            sent.ShouldAllBe(a => a.OccurredAtUtc <= utcNow);
            LocalDay(sent.Single(a => a.Value == 9000), zone).ShouldBe(day.AddDays(-1), $"{zoneId} at {time}");
            LocalDay(sent.Single(a => a.Value == 1000), zone).ShouldBe(day, $"{zoneId} at {time}");
        }
    }

    // Noon UTC is already the next day at UTC+12 and beyond (New Zealand, Fiji, Tonga, Kiribati),
    // so a past day's total shows on the day after. No single UTC time falls on the same civil
    // date in every zone from UTC-12 to UTC+14; fixing it needs the user's time zone.
    [Theory(Skip = "Known gap: past days shift by one day at UTC+12 and beyond (needs the user's time zone).")]
    [InlineData("Pacific/Auckland")] // +13 in December
    [InlineData("Pacific/Tongatapu")] // +13
    [InlineData("Pacific/Kiritimati")] // +14
    public void Poll_YesterdaysTotal_FarEastZones_StaysOnTheUsersYesterday(string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var yesterday = Day.AddDays(-1);
        var utcNow = UtcNow(zone, Day, new TimeOnly(9, 0));

        var sent = StepsPoll.Run(utcNow, new GoogleHealthStepsModel(yesterday, 12000)).Single();

        LocalDay(sent, zone).ShouldBe(yesterday);
    }

    [Theory]
    [InlineData("Pacific/Auckland")]
    [InlineData("Pacific/Tongatapu")]
    [InlineData("Pacific/Kiritimati")]
    public void Poll_TodaysTotal_FarEastZones_LandsOnTheUsersToday(string zoneId)
    {
        // Today is fine even there: noon UTC is still ahead, so the stamp is "now".
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);

        foreach (var time in LocalTimes)
        {
            var utcNow = UtcNow(zone, Day, time);

            var sent = StepsPoll.Run(utcNow, new GoogleHealthStepsModel(Day, 3000)).Single();

            sent.OccurredAtUtc.ShouldBe(utcNow, $"{zoneId} at {time}");
            LocalDay(sent, zone).ShouldBe(Day, $"{zoneId} at {time}");
        }
    }

    private static DateTime UtcNow(TimeZoneInfo zone, DateOnly day, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(time, DateTimeKind.Unspecified), zone);

    private static DateOnly LocalDay(IntegrationActivityItem activity, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(activity.OccurredAtUtc, zone));
}
