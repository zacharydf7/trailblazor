using System.Globalization;

namespace Trailblazor.Tests;

public class WallTimeTests
{
    // Clocks went forward from 2:00 to 3:00 on March 8, 2026, and back from 2:00 to 1:00 on November 1, 2026.
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    [Theory]
    [InlineData(2, 0, "2026-03-08T03:00:00-04:00")]
    [InlineData(2, 30, "2026-03-08T03:30:00-04:00")]
    [InlineData(2, 59, "2026-03-08T03:59:00-04:00")]
    public void ToInstant_ShouldMoveTheTimePastTheGapByItsLength_WhenGivenATimeTheClocksSkip(int hour, int minute,
        string expected)
    {
        var instant = WallTime.ToInstant(new DateTime(2026, 3, 8, hour, minute, 0), NewYork);

        Assert.Equal(DateTimeOffset.Parse(expected), instant);
        Assert.Equal(TimeSpan.FromHours(-4), instant.Offset);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 30)]
    [InlineData(1, 59)]
    public void ToInstant_ShouldReadTheFirstOccurrence_WhenGivenATimeTheClocksRepeat(int hour, int minute)
    {
        var instant = WallTime.ToInstant(new DateTime(2026, 11, 1, hour, minute, 0), NewYork);

        Assert.Equal(new DateTimeOffset(2026, 11, 1, hour, minute, 0, TimeSpan.FromHours(-4)), instant);
    }

    [Theory]
    [InlineData(2026, 3, 8, 1, 59, -5)]
    [InlineData(2026, 3, 8, 3, 0, -4)]
    [InlineData(2026, 11, 1, 0, 59, -4)]
    [InlineData(2026, 11, 1, 2, 0, -5)]
    [InlineData(2026, 7, 4, 12, 0, -4)]
    [InlineData(2026, 1, 15, 12, 0, -5)]
    public void ToInstant_ShouldKeepTheWallTimeWithTheZonesOffset_WhenGivenATimeThatOccursOnce(int year, int month,
        int day, int hour, int minute, int offsetHours)
    {
        var instant = WallTime.ToInstant(new DateTime(year, month, day, hour, minute, 0), NewYork);

        Assert.Equal(new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(offsetHours)), instant);
    }

    // Samoa skipped December 30, 2011 (UTC-10 to UTC+14, base offset now +13), and Caracas skipped 2:30 to 3:00 on
    // May 1, 2016 (UTC-4:30 to UTC-4). TimeZoneInfo.GetUtcOffset reads a skipped time with the base offset instead.
    // .NET on Linux doesn't report these gaps through IsInvalidTime, so there only the moment is checked.
    [Theory]
    [InlineData("Pacific/Apia", "2011-12-30T12:00", "2011-12-31T12:00+14:00")]
    [InlineData("America/Caracas", "2016-05-01T02:45", "2016-05-01T03:15-04:00")]
    public void ToInstant_ShouldUseTheOffsetFromBeforeTheGap_WhenTheZonesBaseOffsetIsAnother(string id, string wall,
        string expected)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
        var skipped = DateTime.Parse(wall, CultureInfo.InvariantCulture);

        var instant = WallTime.ToInstant(skipped, zone);

        var after = DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture);
        Assert.Equal(after, instant);
        if (zone.IsInvalidTime(skipped))
        {
            Assert.Equal(after.Offset, instant.Offset);
        }
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void ToInstant_ShouldReadTheTimeAsAWallTimeInTheZone_WhenGivenATimeOfAnotherKind(DateTimeKind kind)
    {
        var instant = WallTime.ToInstant(new DateTime(2026, 11, 1, 1, 30, 0, kind), NewYork);

        Assert.Equal(new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-4)), instant);
    }
}
