using System.Globalization;

namespace Trailblazor.Tests;

// The examples in RFC 5545 §3.8.5.3 whose parts are in the subset, each at 9:00 in New York. An example that goes on
// forever is checked up to a date, which is the third value.
public class RecurrenceRfcExampleTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    [Theory]
    [InlineData("FREQ=DAILY;COUNT=10", "1997-09-02", null,
        "1997-09-02 1997-09-03 1997-09-04 1997-09-05 1997-09-06 1997-09-07 "
        + "1997-09-08 1997-09-09 1997-09-10 1997-09-11")]
    [InlineData("FREQ=DAILY;INTERVAL=2", "1997-09-02", "1997-11-01",
        "1997-09-02 1997-09-04 1997-09-06 1997-09-08 1997-09-10 1997-09-12 1997-09-14 1997-09-16 1997-09-18 "
        + "1997-09-20 1997-09-22 1997-09-24 1997-09-26 1997-09-28 1997-09-30 1997-10-02 1997-10-04 1997-10-06 "
        + "1997-10-08 1997-10-10 1997-10-12 1997-10-14 1997-10-16 1997-10-18 1997-10-20 1997-10-22 1997-10-24 "
        + "1997-10-26 1997-10-28 1997-10-30")]
    [InlineData("FREQ=DAILY;INTERVAL=10;COUNT=5", "1997-09-02", null,
        "1997-09-02 1997-09-12 1997-09-22 1997-10-02 1997-10-12")]
    [InlineData("FREQ=WEEKLY;COUNT=10", "1997-09-02", null,
        "1997-09-02 1997-09-09 1997-09-16 1997-09-23 1997-09-30 1997-10-07 "
        + "1997-10-14 1997-10-21 1997-10-28 1997-11-04")]
    [InlineData("FREQ=WEEKLY;UNTIL=19971224T000000Z", "1997-09-02", null,
        "1997-09-02 1997-09-09 1997-09-16 1997-09-23 1997-09-30 1997-10-07 1997-10-14 1997-10-21 1997-10-28 "
        + "1997-11-04 1997-11-11 1997-11-18 1997-11-25 1997-12-02 1997-12-09 1997-12-16 1997-12-23")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;WKST=SU", "1997-09-02", "1998-02-18",
        "1997-09-02 1997-09-16 1997-09-30 1997-10-14 1997-10-28 1997-11-11 1997-11-25 1997-12-09 1997-12-23 "
        + "1998-01-06 1998-01-20 1998-02-03 1998-02-17")]
    [InlineData("FREQ=WEEKLY;UNTIL=19971007T000000Z;WKST=SU;BYDAY=TU,TH", "1997-09-02", null,
        "1997-09-02 1997-09-04 1997-09-09 1997-09-11 1997-09-16 1997-09-18 "
        + "1997-09-23 1997-09-25 1997-09-30 1997-10-02")]
    [InlineData("FREQ=WEEKLY;COUNT=10;WKST=SU;BYDAY=TU,TH", "1997-09-02", null,
        "1997-09-02 1997-09-04 1997-09-09 1997-09-11 1997-09-16 1997-09-18 "
        + "1997-09-23 1997-09-25 1997-09-30 1997-10-02")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;UNTIL=19971224T000000Z;WKST=SU;BYDAY=MO,WE,FR", "1997-09-01", null,
        "1997-09-01 1997-09-03 1997-09-05 1997-09-15 1997-09-17 1997-09-19 1997-09-29 1997-10-01 1997-10-03 "
        + "1997-10-13 1997-10-15 1997-10-17 1997-10-27 1997-10-29 1997-10-31 1997-11-10 1997-11-12 1997-11-14 "
        + "1997-11-24 1997-11-26 1997-11-28 1997-12-08 1997-12-10 1997-12-12 1997-12-22")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;COUNT=8;WKST=SU;BYDAY=TU,TH", "1997-09-02", null,
        "1997-09-02 1997-09-04 1997-09-16 1997-09-18 1997-09-30 1997-10-02 1997-10-14 1997-10-16")]
    [InlineData("FREQ=MONTHLY;COUNT=10;BYDAY=1FR", "1997-09-05", null,
        "1997-09-05 1997-10-03 1997-11-07 1997-12-05 1998-01-02 1998-02-06 "
        + "1998-03-06 1998-04-03 1998-05-01 1998-06-05")]
    [InlineData("FREQ=MONTHLY;UNTIL=19971224T000000Z;BYDAY=1FR", "1997-09-05", null,
        "1997-09-05 1997-10-03 1997-11-07 1997-12-05")]
    [InlineData("FREQ=MONTHLY;INTERVAL=2;COUNT=10;BYDAY=1SU,-1SU", "1997-09-07", null,
        "1997-09-07 1997-09-28 1997-11-02 1997-11-30 1998-01-04 1998-01-25 "
        + "1998-03-01 1998-03-29 1998-05-03 1998-05-31")]
    [InlineData("FREQ=MONTHLY;COUNT=6;BYDAY=-2MO", "1997-09-22", null,
        "1997-09-22 1997-10-20 1997-11-17 1997-12-22 1998-01-19 1998-02-16")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=-3", "1997-09-28", "1998-03-01",
        "1997-09-28 1997-10-29 1997-11-28 1997-12-29 1998-01-29 1998-02-26")]
    [InlineData("FREQ=MONTHLY;COUNT=10;BYMONTHDAY=2,15", "1997-09-02", null,
        "1997-09-02 1997-09-15 1997-10-02 1997-10-15 1997-11-02 1997-11-15 "
        + "1997-12-02 1997-12-15 1998-01-02 1998-01-15")]
    [InlineData("FREQ=MONTHLY;COUNT=10;BYMONTHDAY=1,-1", "1997-09-30", null,
        "1997-09-30 1997-10-01 1997-10-31 1997-11-01 1997-11-30 1997-12-01 "
        + "1997-12-31 1998-01-01 1998-01-31 1998-02-01")]
    [InlineData("FREQ=MONTHLY;INTERVAL=18;COUNT=10;BYMONTHDAY=10,11,12,13,14,15", "1997-09-10", null,
        "1997-09-10 1997-09-11 1997-09-12 1997-09-13 1997-09-14 1997-09-15 "
        + "1999-03-10 1999-03-11 1999-03-12 1999-03-13")]
    [InlineData("FREQ=MONTHLY;INTERVAL=2;BYDAY=TU", "1997-09-02", "1998-04-01",
        "1997-09-02 1997-09-09 1997-09-16 1997-09-23 1997-09-30 1997-11-04 1997-11-11 1997-11-18 1997-11-25 "
        + "1998-01-06 1998-01-13 1998-01-20 1998-01-27 1998-03-03 1998-03-10 1998-03-17 1998-03-24 1998-03-31")]
    [InlineData("FREQ=YEARLY;COUNT=10;BYMONTH=6,7", "1997-06-10", null,
        "1997-06-10 1997-07-10 1998-06-10 1998-07-10 1999-06-10 1999-07-10 "
        + "2000-06-10 2000-07-10 2001-06-10 2001-07-10")]
    [InlineData("FREQ=YEARLY;INTERVAL=2;COUNT=10;BYMONTH=1,2,3", "1997-03-10", null,
        "1997-03-10 1999-01-10 1999-02-10 1999-03-10 2001-01-10 2001-02-10 "
        + "2001-03-10 2003-01-10 2003-02-10 2003-03-10")]
    [InlineData("FREQ=YEARLY;BYDAY=20MO", "1997-05-19", "2000-01-01", "1997-05-19 1998-05-18 1999-05-17")]
    [InlineData("FREQ=YEARLY;BYMONTH=3;BYDAY=TH", "1997-03-13", "2000-01-01",
        "1997-03-13 1997-03-20 1997-03-27 1998-03-05 1998-03-12 1998-03-19 1998-03-26 1999-03-04 1999-03-11 "
        + "1999-03-18 1999-03-25")]
    [InlineData("FREQ=YEARLY;BYDAY=TH;BYMONTH=6,7,8", "1997-06-05", "2000-01-01",
        "1997-06-05 1997-06-12 1997-06-19 1997-06-26 1997-07-03 1997-07-10 1997-07-17 1997-07-24 1997-07-31 "
        + "1997-08-07 1997-08-14 1997-08-21 1997-08-28 1998-06-04 1998-06-11 1998-06-18 1998-06-25 1998-07-02 "
        + "1998-07-09 1998-07-16 1998-07-23 1998-07-30 1998-08-06 1998-08-13 1998-08-20 1998-08-27 1999-06-03 "
        + "1999-06-10 1999-06-17 1999-06-24 1999-07-01 1999-07-08 1999-07-15 1999-07-22 1999-07-29 1999-08-05 "
        + "1999-08-12 1999-08-19 1999-08-26")]
    [InlineData("FREQ=MONTHLY;BYDAY=SA;BYMONTHDAY=7,8,9,10,11,12,13", "1997-09-13", "1998-07-01",
        "1997-09-13 1997-10-11 1997-11-08 1997-12-13 1998-01-10 1998-02-07 "
        + "1998-03-07 1998-04-11 1998-05-09 1998-06-13")]
    [InlineData("FREQ=YEARLY;INTERVAL=4;BYMONTH=11;BYDAY=TU;BYMONTHDAY=2,3,4,5,6,7,8", "1996-11-05", "2005-01-01",
        "1996-11-05 2000-11-07 2004-11-02")]
    [InlineData("FREQ=MONTHLY;COUNT=3;BYDAY=TU,WE,TH;BYSETPOS=3", "1997-09-04", null,
        "1997-09-04 1997-10-07 1997-11-06")]
    [InlineData("FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-2", "1997-09-29", "1998-04-01",
        "1997-09-29 1997-10-30 1997-11-27 1997-12-30 1998-01-29 1998-02-26 1998-03-30")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;COUNT=4;BYDAY=TU,SU;WKST=MO", "1997-08-05", null,
        "1997-08-05 1997-08-10 1997-08-19 1997-08-24")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;COUNT=4;BYDAY=TU,SU;WKST=SU", "1997-08-05", null,
        "1997-08-05 1997-08-17 1997-08-19 1997-08-31")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=15,30;COUNT=5", "2007-01-15", null,
        "2007-01-15 2007-01-30 2007-02-15 2007-03-15 2007-03-30")]
    public void Occurrences_ShouldGiveTheRfcExamplesDates_WhenGivenItsRule(string rule, string start, string? until,
        string expected)
    {
        var first = NineAm(start);
        var to = until is null ? DateTimeOffset.MaxValue : At(DateTime.Parse(until, CultureInfo.InvariantCulture));

        var occurrences = Recurrence.Parse(rule).Occurrences(first, NewYork, first, to);

        Assert.Equal(expected.Split(' ').Select(NineAm), occurrences.Select(occurrence => occurrence.Start));
    }

    // The example lists 9:00 EDT to October 25, then 9:00 EST from October 26, when the clocks went back.
    [Fact]
    public void Occurrences_ShouldKeepNineInTheMorningAcrossTheChange_WhenGivenTheRfcsDailyUntilExample()
    {
        var first = new DateTimeOffset(1997, 9, 2, 9, 0, 0, TimeSpan.FromHours(-4));

        var starts = Recurrence.Parse("FREQ=DAILY;UNTIL=19971224T000000Z")
            .Occurrences(first, NewYork, first, DateTimeOffset.MaxValue)
            .Select(occurrence => occurrence.Start).ToList();

        Assert.Equal(113, starts.Count);
        Assert.Equal(new DateTimeOffset(1997, 10, 25, 13, 0, 0, TimeSpan.Zero), starts[53]);
        Assert.Equal(new DateTimeOffset(1997, 10, 26, 14, 0, 0, TimeSpan.Zero), starts[54]);
        Assert.Equal(new DateTimeOffset(1997, 12, 23, 14, 0, 0, TimeSpan.Zero), starts[^1]);
        Assert.Equal(TimeSpan.FromHours(-5), starts[^1].Offset);
    }

    [Theory]
    [InlineData("FREQ=YEARLY;UNTIL=20000131T140000Z;BYMONTH=1;BYDAY=SU,MO,TU,WE,TH,FR,SA")]
    [InlineData("FREQ=DAILY;UNTIL=20000131T140000Z;BYMONTH=1")]
    public void Occurrences_ShouldGiveEveryDayInJanuaryForThreeYears_WhenGivenEitherOfTheRfcsRules(string rule)
    {
        var first = NineAm("1998-01-01");
        var expected = new[] { 1998, 1999, 2000 }
            .SelectMany(year => Enumerable.Range(1, 31).Select(day => At(new DateTime(year, 1, day, 9, 0, 0))));

        var occurrences = Recurrence.Parse(rule).Occurrences(first, NewYork, first, DateTimeOffset.MaxValue);

        Assert.Equal(expected, occurrences.Select(occurrence => occurrence.Start));
    }

    // The example has an EXDATE for its start, which RFC 5545 counts as the first occurrence even though it isn't a
    // Friday the 13th.
    [Fact]
    public void Occurrences_ShouldGiveEachFridayTheThirteenth_WhenGivenTheRfcsExampleWithItsExdate()
    {
        var first = NineAm("1997-09-02");
        var exceptions = new RecurrenceExceptions { Excluded = [first] };

        var occurrences = Recurrence.Parse("FREQ=MONTHLY;BYDAY=FR;BYMONTHDAY=13")
            .Occurrences(first, NewYork, first, NineAm("2001-01-01"), exceptions);

        Assert.Equal(new[] { "1998-02-13", "1998-03-13", "1998-11-13", "1999-08-13", "2000-10-13" }.Select(NineAm),
            occurrences.Select(occurrence => occurrence.Start));
    }

    private static DateTimeOffset NineAm(string date) =>
        At(DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddHours(9));

    // None of the examples' times falls in an hour the clocks skip or repeat, so the zone's offset is the only one.
    private static DateTimeOffset At(DateTime wall) => new(wall, NewYork.GetUtcOffset(wall));
}
