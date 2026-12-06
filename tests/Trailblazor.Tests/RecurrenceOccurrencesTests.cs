namespace Trailblazor.Tests;

public class RecurrenceOccurrencesTests
{
    // Clocks went forward from 2:00 to 3:00 on March 8, 2026, and back from 2:00 to 1:00 on November 1, 2026.
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    // Clocks went forward from 2:00 to 3:00 on October 4, 2026.
    private static readonly TimeZoneInfo Sydney = TimeZoneInfo.FindSystemTimeZoneById("Australia/Sydney");

    private static readonly DateTimeOffset Never = DateTimeOffset.MaxValue;

    [Fact]
    public void Occurrences_ShouldMoveAnOccurrencePastTheGap_WhenItFallsInAnHourTheClocksSkip()
    {
        var start = new DateTimeOffset(2026, 3, 7, 2, 30, 0, TimeSpan.FromHours(-5));

        var starts = Starts(Recurrence.Parse("FREQ=DAILY;COUNT=3"), start, NewYork);

        Assert.Equal([start, new(2026, 3, 8, 3, 30, 0, TimeSpan.FromHours(-4)), new(2026, 3, 9, 2, 30, 0,
            TimeSpan.FromHours(-4))], starts);
        Assert.Equal(TimeSpan.FromHours(-4), starts[1].Offset);
    }

    [Fact]
    public void Occurrences_ShouldKeepTheStartsTime_WhenTheStartIsInTheGapWithTheOffsetFromBeforeIt()
    {
        var start = new DateTimeOffset(2026, 3, 8, 2, 30, 0, TimeSpan.FromHours(-5));

        var starts = Starts(Recurrence.Parse("FREQ=DAILY;COUNT=3"), start, NewYork);

        Assert.Equal([start, new(2026, 3, 9, 2, 30, 0, TimeSpan.FromHours(-4)), new(2026, 3, 10, 2, 30, 0,
            TimeSpan.FromHours(-4))], starts);
    }

    [Fact]
    public void Occurrences_ShouldMoveAnOccurrencePastTheGap_WhenTheZoneIsInTheSouthernHemisphere()
    {
        var start = new DateTimeOffset(2026, 9, 27, 2, 15, 0, TimeSpan.FromHours(10));

        var starts = Starts(Recurrence.Parse("FREQ=WEEKLY;COUNT=3"), start, Sydney);

        Assert.Equal([start, new(2026, 10, 4, 3, 15, 0, TimeSpan.FromHours(11)), new(2026, 10, 11, 2, 15, 0,
            TimeSpan.FromHours(11))], starts);
    }

    [Fact]
    public void Occurrences_ShouldTakeTheFirstOfTheTwo_WhenAnOccurrenceFallsInAnHourTheClocksRepeat()
    {
        var start = new DateTimeOffset(2026, 10, 31, 1, 30, 0, TimeSpan.FromHours(-4));

        var starts = Starts(Recurrence.Parse("FREQ=DAILY;COUNT=3"), start, NewYork);

        Assert.Equal([start, new(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-4)), new(2026, 11, 2, 1, 30, 0,
            TimeSpan.FromHours(-5))], starts);
    }

    [Fact]
    public void Occurrences_ShouldStartWithTheGivenInstant_WhenTheStartIsTheSecondOfTwoRepeatedTimes()
    {
        var start = new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-5));

        var starts = Starts(Recurrence.Parse("FREQ=DAILY;COUNT=2"), start, NewYork);

        Assert.Equal([start, new(2026, 11, 2, 1, 30, 0, TimeSpan.FromHours(-5))], starts);
        Assert.Equal(TimeSpan.FromHours(-5), starts[0].Offset);
    }

    [Theory]
    [InlineData("FREQ=YEARLY;COUNT=3", "2024-02-29", "2024-02-29 2028-02-29 2032-02-29")]
    [InlineData("FREQ=YEARLY;COUNT=2;BYMONTH=2;BYMONTHDAY=29", "2096-02-29", "2096-02-29 2104-02-29")]
    [InlineData("FREQ=YEARLY;COUNT=3;BYMONTH=2;BYMONTHDAY=-1", "2027-02-28", "2027-02-28 2028-02-29 2029-02-28")]
    [InlineData("FREQ=MONTHLY;COUNT=4", "2027-01-31", "2027-01-31 2027-03-31 2027-05-31 2027-07-31")]
    [InlineData("FREQ=MONTHLY;COUNT=3;BYMONTHDAY=-1", "2028-01-31", "2028-01-31 2028-02-29 2028-03-31")]
    [InlineData("FREQ=YEARLY;COUNT=2;BYMONTH=2;BYDAY=-1MO", "2028-02-28", "2028-02-28 2029-02-26")]
    public void Occurrences_ShouldKeepToRealDates_WhenTheRuleMeetsLeapDaysOrShortMonths(string rule, string start,
        string expected)
    {
        var first = Noon(start);

        var starts = Starts(Recurrence.Parse(rule), first, NewYork);

        Assert.Equal(expected.Split(' ').Select(Noon), starts);
    }

    [Fact]
    public void Occurrences_ShouldBeginAtTheFirstMatch_WhenTheStartDoesntMatchTheRule()
    {
        var tuesday = Noon("2027-03-02");

        var starts = Starts(Recurrence.Parse("FREQ=WEEKLY;COUNT=2;BYDAY=MO"), tuesday, NewYork);

        Assert.Equal([Noon("2027-03-08"), Noon("2027-03-15")], starts);
    }

    [Fact]
    public void Occurrences_ShouldKeepTheStartsSeconds_WhenTheStartHasThem()
    {
        var start = new DateTimeOffset(2027, 3, 2, 9, 0, 30, 250, TimeSpan.FromHours(-5));

        var starts = Starts(Recurrence.Parse("FREQ=DAILY;COUNT=2"), start, NewYork);

        Assert.Equal([start, start.AddDays(1)], starts);
    }

    [Fact]
    public void Occurrences_ShouldIncludeTheRangesStartAndLeaveOutItsEnd_WhenOccurrencesFallOnThem()
    {
        var start = Noon("2027-03-01");

        var occurrences = Recurrence.Parse("FREQ=DAILY").Occurrences(start, NewYork, Noon("2027-03-03"),
            Noon("2027-03-06"));

        Assert.Equal([Noon("2027-03-03"), Noon("2027-03-04"), Noon("2027-03-05")],
            occurrences.Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void Occurrences_ShouldCountFromTheSeriesStart_WhenTheRangeStartsLater()
    {
        var start = Noon("2027-03-01");

        var occurrences = Recurrence.Parse("FREQ=DAILY;COUNT=5").Occurrences(start, NewYork, Noon("2027-03-04"), Never);

        Assert.Equal([Noon("2027-03-04"), Noon("2027-03-05")], occurrences.Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void Occurrences_ShouldLeaveOutExcludedOccurrencesAndStillCountThem_WhenGivenExdates()
    {
        var start = Noon("2027-03-01");
        var exceptions = new RecurrenceExceptions { Excluded = [Noon("2027-03-08"), Noon("2027-04-05")] };

        var occurrences = Recurrence.Parse("FREQ=WEEKLY;COUNT=4").Occurrences(start, NewYork, start, Never, exceptions);

        Assert.Equal([Noon("2027-03-01"), Noon("2027-03-15"), Noon("2027-03-22")],
            occurrences.Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void Occurrences_ShouldListAMovedOccurrenceWhereItIsNow_WhenGivenAChangedOne()
    {
        var start = Noon("2027-03-01");
        var moved = Noon("2027-03-08").AddHours(3);
        var exceptions = new RecurrenceExceptions { Changed = new Dictionary<DateTimeOffset, DateTimeOffset>
        {
            [Noon("2027-03-08")] = moved,
            [Noon("2027-03-29")] = Noon("2027-03-10"),
            [Noon("2027-03-15")] = Noon("2027-04-30"),
        } };

        var occurrences = Recurrence.Parse("FREQ=WEEKLY").Occurrences(start, NewYork, start, Noon("2027-03-23"),
            exceptions);

        Assert.Equal([new RecurrenceOccurrence(start, start), new(moved, Noon("2027-03-08")),
            new(Noon("2027-03-10"), Noon("2027-03-29")), new(Noon("2027-03-22"), Noon("2027-03-22"))], occurrences);
    }

    [Fact]
    public void Occurrences_ShouldLeaveOutAMovedOccurrence_WhenTheRuleNoLongerGivesItsOriginalStart()
    {
        var start = Noon("2027-03-01");
        var exceptions = new RecurrenceExceptions { Changed = new Dictionary<DateTimeOffset, DateTimeOffset>
        {
            [Noon("2027-03-22")] = Noon("2027-03-10"),
            [Noon("2027-03-02")] = Noon("2027-03-11"),
        } };

        var occurrences = Recurrence.Parse("FREQ=WEEKLY;COUNT=3").Occurrences(start, NewYork, start, Never,
            exceptions);

        Assert.Equal([Noon("2027-03-01"), Noon("2027-03-08"), Noon("2027-03-15")],
            occurrences.Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void Occurrences_ShouldListAMovedOccurrence_WhenItsOriginalStartIsBeforeTheRange()
    {
        var exceptions = new RecurrenceExceptions { Changed = new Dictionary<DateTimeOffset, DateTimeOffset>
        {
            [Noon("2027-03-08")] = Noon("2027-03-10"),
        } };

        var occurrences = Recurrence.Parse("FREQ=WEEKLY").Occurrences(Noon("2027-03-01"), NewYork, Noon("2027-03-09"),
            Noon("2027-03-15"), exceptions);

        Assert.Equal([new RecurrenceOccurrence(Noon("2027-03-10"), Noon("2027-03-08"))], occurrences);
    }

    [Fact]
    public void Occurrences_ShouldKeepTheZonesWallTime_WhenTheStartIsGivenInUtc()
    {
        var start = new DateTimeOffset(2027, 3, 12, 14, 0, 0, TimeSpan.Zero);

        var starts = Starts(Recurrence.Parse("FREQ=DAILY;COUNT=3"), start, NewYork);

        Assert.Equal([start, new(2027, 3, 13, 9, 0, 0, TimeSpan.FromHours(-5)), new(2027, 3, 14, 13, 0, 0,
            TimeSpan.Zero)], starts);
    }

    [Fact]
    public void Occurrences_ShouldLeaveOutAChangedOccurrence_WhenItIsAlsoExcluded()
    {
        var start = Noon("2027-03-01");
        var second = Noon("2027-03-02");
        var exceptions = new RecurrenceExceptions
        {
            Excluded = [second],
            Changed = new Dictionary<DateTimeOffset, DateTimeOffset> { [second] = second.AddHours(1) },
        };

        var occurrences = Recurrence.Parse("FREQ=DAILY;COUNT=3").Occurrences(start, NewYork, start, Never, exceptions);

        Assert.Equal([Noon("2027-03-01"), Noon("2027-03-03")], occurrences.Select(occurrence => occurrence.Start));
    }

    [Theory]
    [InlineData("FREQ=YEARLY;BYMONTH=2;BYMONTHDAY=30")]
    [InlineData("FREQ=MONTHLY;COUNT=5;BYMONTH=4,6,9,11;BYMONTHDAY=31")]
    [InlineData("FREQ=DAILY;COUNT=5;BYMONTH=2;BYMONTHDAY=-30")]
    [InlineData("FREQ=WEEKLY;INTERVAL=3;BYMONTH=2;BYMONTHDAY=30;BYDAY=MO")]
    public void Occurrences_ShouldReturnNothing_WhenTheRuleNeverMatches(string rule)
    {
        var start = Noon("2027-03-01");

        var occurrences = Recurrence.Parse(rule).Occurrences(start, NewYork, start, Never);

        Assert.Empty(occurrences);
    }

    // Every 700 years from 2100, February 29 first comes in 2800, more than one 400-year turn of the calendar later.
    [Fact]
    public void Occurrences_ShouldFindASparseMatch_WhenItIsCenturiesAfterTheStart()
    {
        var start = Noon("2100-02-28");

        var starts = Starts(Recurrence.Parse("FREQ=YEARLY;INTERVAL=700;COUNT=1;BYMONTH=2;BYMONTHDAY=29"), start,
            NewYork);

        Assert.Equal([Noon("2800-02-29")], starts);
    }

    [Fact]
    public void Occurrences_ShouldReturnTheMostAllowed_WhenTheRangeHoldsExactlyThatMany()
    {
        var start = Noon("2027-03-01");

        var occurrences = new Recurrence(RecurrenceFrequency.Daily, count: Recurrence.MaxOccurrences)
            .Occurrences(start, NewYork, start, Never);

        Assert.Equal(Recurrence.MaxOccurrences, occurrences.Count);
    }

    [Fact]
    public void Occurrences_ShouldThrowRatherThanReturnSome_WhenTheRangeHoldsMoreThanAllowed()
    {
        var start = Noon("2027-03-01");

        var error = Assert.Throws<InvalidOperationException>(() =>
            Recurrence.Parse("FREQ=DAILY").Occurrences(start, NewYork, start, start.AddYears(100)));

        Assert.Contains("10000", error.Message);
    }

    [Fact]
    public void Occurrences_ShouldThrow_WhenTheRangeEndsBeforeItStarts()
    {
        var start = Noon("2027-03-01");

        Assert.Throws<ArgumentException>(() =>
            Recurrence.Parse("FREQ=DAILY").Occurrences(start, NewYork, start.AddDays(2), start.AddDays(1)));
    }

    private static List<DateTimeOffset> Starts(Recurrence recurrence, DateTimeOffset start, TimeZoneInfo zone) =>
        [.. recurrence.Occurrences(start, zone, start, Never).Select(occurrence => occurrence.Start)];

    private static DateTimeOffset Noon(string date)
    {
        var wall = DateTime.ParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
            .AddHours(12);
        return new(wall, NewYork.GetUtcOffset(wall));
    }
}
