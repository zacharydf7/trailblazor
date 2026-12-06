namespace Trailblazor.Tests;

public class RecurrenceParseTests
{
    [Theory]
    [InlineData("FREQ=DAILY")]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;BYDAY=MO,WE,FR;WKST=SU")]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,WE;UNTIL=20270331T000000Z", "FREQ=WEEKLY;UNTIL=20270331T000000Z;BYDAY=MO,WE")]
    [InlineData("FREQ=MONTHLY;COUNT=10;BYDAY=1SU,-1SU")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=-3")]
    [InlineData("FREQ=MONTHLY;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-2")]
    [InlineData("FREQ=YEARLY;INTERVAL=4;BYMONTH=11;BYMONTHDAY=2,3,4,5,6,7,8;BYDAY=TU")]
    [InlineData("FREQ=DAILY;UNTIL=19970905T080000")]
    [InlineData("FREQ=DAILY;UNTIL=19970905")]
    [InlineData("FREQ=DAILY;INTERVAL=1;WKST=MO", "FREQ=DAILY")]
    [InlineData("FREQ=MONTHLY;BYDAY=+2MO", "FREQ=MONTHLY;BYDAY=2MO")]
    public void ToString_ShouldWriteTheRuleBackInOneOrder_WhenGivenAParsedRule(string rule, string? written = null)
    {
        var text = Recurrence.Parse(rule).ToString();

        Assert.Equal(written ?? rule, text);
    }

    [Theory]
    [InlineData("freq=weekly;byday=mo,we")]
    [InlineData("RRULE:FREQ=WEEKLY;BYDAY=MO,WE")]
    [InlineData("rrule:FREQ=WEEKLY;BYDAY=MO,WE")]
    [InlineData("  FREQ=WEEKLY ; BYDAY=MO,WE ;")]
    public void Parse_ShouldReadTheRule_WhenItHasAnotherCaseAPrefixOrSpaces(string rule)
    {
        var recurrence = Recurrence.Parse(rule);

        Assert.Equal("FREQ=WEEKLY;BYDAY=MO,WE", recurrence.ToString());
    }

    [Fact]
    public void Parse_ShouldReadEveryPartOfTheSubset_WhenGivenThemAll()
    {
        var recurrence = Recurrence.Parse(
            "FREQ=YEARLY;INTERVAL=2;COUNT=6;BYMONTH=3,9;BYMONTHDAY=-1,1;BYDAY=MO,-2FR;BYSETPOS=1,-1;WKST=SU");

        Assert.Equal(RecurrenceFrequency.Yearly, recurrence.Frequency);
        Assert.Equal(2, recurrence.Interval);
        Assert.Equal(6, recurrence.Count);
        Assert.Null(recurrence.Until);
        Assert.Equal([3, 9], recurrence.ByMonth);
        Assert.Equal([-1, 1], recurrence.ByMonthDay);
        Assert.Equal([new RecurrenceDay(DayOfWeek.Monday), new RecurrenceDay(DayOfWeek.Friday, -2)], recurrence.ByDay);
        Assert.Equal([1, -1], recurrence.BySetPosition);
        Assert.Equal(DayOfWeek.Sunday, recurrence.WeekStart);
    }

    [Theory]
    [InlineData("FREQ=DAILY;UNTIL=20270331T143000Z", 2027, 3, 31, 14, 30, DateTimeKind.Utc)]
    [InlineData("FREQ=DAILY;UNTIL=20270331T143000", 2027, 3, 31, 14, 30, DateTimeKind.Unspecified)]
    [InlineData("FREQ=DAILY;UNTIL=20270331", 2027, 3, 31, 0, 0, DateTimeKind.Unspecified)]
    public void Parse_ShouldReadUntilAsAnInstantOrAWallTime_WhenItEndsInZOrDoesnt(string rule, int year, int month,
        int day, int hour, int minute, DateTimeKind kind)
    {
        var until = Recurrence.Parse(rule).Until;

        Assert.Equal(new DateTime(year, month, day, hour, minute, 0), until);
        Assert.Equal(kind, until!.Value.Kind);
    }

    // RFC 5545's examples of BYYEARDAY, BYWEEKNO, sub-daily frequencies, BYHOUR and BYMINUTE, plus the rest of the
    // parts outside the subset.
    [Theory]
    [InlineData("FREQ=YEARLY;INTERVAL=3;COUNT=10;BYYEARDAY=1,100,200", "BYYEARDAY")]
    [InlineData("FREQ=YEARLY;BYWEEKNO=20;BYDAY=MO", "BYWEEKNO")]
    [InlineData("FREQ=HOURLY;INTERVAL=3;UNTIL=19970902T170000Z", "FREQ=HOURLY")]
    [InlineData("FREQ=MINUTELY;INTERVAL=15;COUNT=6", "FREQ=MINUTELY")]
    [InlineData("FREQ=SECONDLY", "FREQ=SECONDLY")]
    [InlineData("FREQ=DAILY;BYHOUR=9,10,11,12,13,14,15,16;BYMINUTE=0,20,40", "BYHOUR")]
    [InlineData("FREQ=DAILY;BYMINUTE=0,20,40", "BYMINUTE")]
    [InlineData("FREQ=DAILY;BYSECOND=0", "BYSECOND")]
    [InlineData("RSCALE=GREGORIAN;FREQ=YEARLY", "RSCALE")]
    [InlineData("FREQ=MONTHLY;SKIP=FORWARD", "SKIP")]
    [InlineData("FREQ=DAILY;X-NAME=1", "X-NAME")]
    public void Parse_ShouldThrowNamingThePart_WhenTheRuleHasAPartOutsideTheSubset(string rule, string part)
    {
        var error = Assert.Throws<FormatException>(() => Recurrence.Parse(rule));

        Assert.Contains(part, error.Message);
    }

    // Some come from python-dateutil's tests (testStrEmptyByDay, testStrInvalidByDay, testStrInvalidUntil and
    // testBadBySetPos) and rrule.js's ("interval 0"); see src/Trailblazor/THIRD-PARTY-NOTICES.md.
    [Theory]
    [InlineData("COUNT=3", "FREQ")]
    [InlineData("FREQ=FORTNIGHTLY", "FREQ=FORTNIGHTLY")]
    [InlineData("FREQ=DAILY;FREQ=WEEKLY", "FREQ")]
    [InlineData("FREQ=DAILY;COUNT", "COUNT")]
    [InlineData("FREQ=DAILY;INTERVAL=0", "INTERVAL")]
    [InlineData("FREQ=DAILY;INTERVAL=two", "INTERVAL=TWO")]
    [InlineData("FREQ=DAILY;COUNT=0", "COUNT")]
    [InlineData("FREQ=DAILY;COUNT=3;UNTIL=20270331T000000Z", "COUNT and UNTIL")]
    [InlineData("FREQ=WEEKLY;BYDAY=;WKST=SU", "BYDAY")]
    [InlineData("FREQ=WEEKLY;BYDAY=-1OK;WKST=SU", "BYDAY=-1OK")]
    [InlineData("FREQ=MONTHLY;BYDAY=54MO", "BYDAY=54MO")]
    [InlineData("FREQ=MONTHLY;BYDAY=0MO", "BYDAY=0MO")]
    [InlineData("FREQ=WEEKLY;BYDAY=1MO", "BYDAY")]
    [InlineData("FREQ=DAILY;BYDAY=-1FR", "BYDAY")]
    [InlineData("FREQ=YEARLY;UNTIL=TheCowsComeHome;BYDAY=1TU,-1TH", "UNTIL=THECOWSCOMEHOME")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=32", "BYMONTHDAY")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=0", "BYMONTHDAY")]
    [InlineData("FREQ=YEARLY;BYMONTH=13", "BYMONTH")]
    [InlineData("FREQ=MONTHLY;COUNT=1;BYSETPOS=0;BYDAY=MO", "BYSETPOS")]
    [InlineData("FREQ=MONTHLY;COUNT=1;BYSETPOS=-1,0,1;BYDAY=MO", "BYSETPOS")]
    [InlineData("FREQ=MONTHLY;BYSETPOS=1", "BYSETPOS")]
    [InlineData("FREQ=WEEKLY;WKST=XX", "WKST=XX")]
    public void Parse_ShouldThrowNamingThePart_WhenTheRuleIsntValid(string rule, string part)
    {
        var error = Assert.Throws<FormatException>(() => Recurrence.Parse(rule));

        Assert.Contains(part, error.Message);
    }

    [Fact]
    public void Constructor_ShouldThrowNamingThePart_WhenGivenACountAndAnEnd()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Recurrence(RecurrenceFrequency.Daily, count: 3, until: new DateTime(2027, 3, 31)));

        Assert.Equal("COUNT and UNTIL can't both be set.", error.Message);
    }

    [Fact]
    public void Constructor_ShouldTakeALocalEndAsAnInstant_WhenGivenOne()
    {
        var local = new DateTime(2027, 3, 31, 12, 0, 0, DateTimeKind.Local);

        var recurrence = new Recurrence(RecurrenceFrequency.Daily, until: local);

        Assert.Equal(local.ToUniversalTime(), recurrence.Until);
        Assert.Equal(DateTimeKind.Utc, recurrence.Until!.Value.Kind);
    }

    [Fact]
    public void ToString_ShouldWriteTheRuleTheConstructorWasGiven_WhenCalled()
    {
        var recurrence = new Recurrence(RecurrenceFrequency.Monthly, interval: 2,
            byDay: [new(DayOfWeek.Tuesday, 2), new(DayOfWeek.Tuesday, 2), new(DayOfWeek.Thursday, -1)]);

        Assert.Equal("FREQ=MONTHLY;INTERVAL=2;BYDAY=2TU,-1TH", recurrence.ToString());
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 0, "MO")]
    [InlineData(DayOfWeek.Sunday, 3, "3SU")]
    [InlineData(DayOfWeek.Friday, -1, "-1FR")]
    public void RecurrenceDay_ShouldWriteItselfAsByDayDoes_WhenGivenADayAndPlace(DayOfWeek day, int ordinal,
        string expected)
    {
        Assert.Equal(expected, new RecurrenceDay(day, ordinal).ToString());
    }

    [Fact]
    public void RecurrenceDay_ShouldThrow_WhenGivenAPlacePast53()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RecurrenceDay(DayOfWeek.Monday, 54));
    }
}
