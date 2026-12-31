namespace Trailblazor.Tests;

public class RecurrenceSeriesTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    // Monday, March 1, 2027, 9:00 in New York.
    private static readonly DateTimeOffset Start = new(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(-5));

    private static RecurrenceSeries Series(string rule) =>
        new(Recurrence.Parse(rule), Start, TimeSpan.FromHours(1), NewYork);

    private static DateTimeOffset At(int month, int day, int hour, int offset = -5) =>
        new(2027, month, day, hour, 0, 0, TimeSpan.FromHours(offset));

    [Fact]
    public void Occurrences_ShouldIncludeOneThatStartedBeforeTheRange_WhenItRunsIntoIt()
    {
        var series = Series("FREQ=DAILY");

        var occurrences = series.Occurrences(At(3, 2, 9).AddMinutes(30), At(3, 3, 9));

        Assert.Equal([At(3, 2, 9)], occurrences.Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void Exclude_ShouldTakeTheOccurrenceOut_WhenGivenItsOriginalStart()
    {
        var moved = Series("FREQ=DAILY;COUNT=3") with
        {
            Exceptions = new()
            {
                Changed = new Dictionary<DateTimeOffset, DateTimeOffset> { [At(3, 2, 9)] = At(3, 2, 15) },
            },
        };

        var series = moved.Exclude(At(3, 2, 9));

        Assert.Equal([At(3, 1, 9), At(3, 3, 9)],
            series.Occurrences(At(3, 1, 0), At(3, 5, 0)).Select(occurrence => occurrence.Start));
        Assert.Empty(series.Exceptions.Changed);
    }

    [Fact]
    public void MoveAll_ShouldMoveEveryOccurrenceAndTheRulesWeekdays_WhenTheOccurrenceMovesADayLater()
    {
        var series = Series("FREQ=WEEKLY;BYDAY=MO,WE;UNTIL=20270331T140000Z");

        var moved = series.MoveAll(At(3, 3, 9), At(3, 4, 13), At(3, 4, 15));

        Assert.Equal("FREQ=WEEKLY;UNTIL=20270401T180000Z;BYDAY=TU,TH", moved.Rule.ToString());
        Assert.Equal((At(3, 2, 13), TimeSpan.FromHours(2)), (moved.Start, moved.Length));
    }

    [Fact]
    public void MoveAll_ShouldNameTheNewDatesPlace_WhenTheRuleNamesTheOccurrencesPlaceInItsMonth()
    {
        // The third Monday of March 2027 is the 15th; a day later is the third Tuesday.
        var series = Series("FREQ=MONTHLY;BYDAY=3MO") with { Start = At(3, 15, 9, -4) };

        var moved = series.MoveAll(At(3, 15, 9, -4), At(3, 16, 9, -4), At(3, 16, 10, -4));

        Assert.Equal("FREQ=MONTHLY;BYDAY=3TU", moved.Rule.ToString());
        Assert.Equal(At(4, 20, 9, -4), moved.Occurrences(At(4, 1, 0, -4), At(5, 1, 0, -4)).Single().Start);
    }

    [Theory]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=1,15", 1, 3, "FREQ=MONTHLY;BYMONTHDAY=3,17")]
    [InlineData("FREQ=MONTHLY;BYMONTHDAY=-1", 31, 30, "FREQ=MONTHLY;BYMONTHDAY=-2")]
    [InlineData("FREQ=YEARLY;BYMONTH=3;BYMONTHDAY=1", 1, 33, "FREQ=YEARLY;BYMONTH=4;BYMONTHDAY=2")]
    public void MoveAll_ShouldMoveTheRulesMonthDaysAndMonths_WhenTheOccurrenceMovesToAnotherDay(string rule,
        int fromDay, int toDay, string expected)
    {
        // Days past March 31 fall in April.
        var (from, to) = (new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(-5)).AddDays(fromDay - 1),
            new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(-5)).AddDays(toDay - 1));

        var moved = Series(rule).MoveAll(from, to, to.AddHours(1));

        Assert.Equal(expected, moved.Rule.ToString());
    }

    [Fact]
    public void MoveAll_ShouldKeepTheRemovedAndMovedOccurrencesPlaces_WhenTheSeriesMoves()
    {
        var series = Series("FREQ=DAILY") with
        {
            Exceptions = new()
            {
                Excluded = [At(3, 3, 9)],
                Changed = new Dictionary<DateTimeOffset, DateTimeOffset>
                {
                    [At(3, 2, 9)] = At(3, 2, 11), [At(3, 4, 9)] = At(3, 4, 15),
                },
            },
        };

        var moved = series.MoveAll(At(3, 2, 9), At(3, 3, 10), At(3, 3, 11));

        // The occurrence moved keeps none of its own earlier move.
        Assert.Equal([At(3, 4, 10)], moved.Exceptions.Excluded);
        var change = Assert.Single(moved.Exceptions.Changed);
        Assert.Equal((At(3, 5, 10), At(3, 4, 15)), (change.Key, change.Value));
    }

    [Fact]
    public void MoveAll_ShouldKeepTheLastOccurrence_WhenTheMoveCrossesAClockChangeAndTheEndIsAnInstant()
    {
        // Daily from Saturday, March 7, 2026, before New York's clocks went forward on the 8th, to 9:00 on the 20th.
        var start = new DateTimeOffset(2026, 3, 7, 9, 0, 0, TimeSpan.FromHours(-5));
        var series = new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY;UNTIL=20260320T130000Z"), start,
            TimeSpan.FromHours(1), NewYork);
        var tenth = new DateTimeOffset(2026, 3, 10, 9, 0, 0, TimeSpan.FromHours(-4));

        var moved = series.MoveAll(tenth, tenth.AddDays(2), tenth.AddDays(2).AddHours(1));

        Assert.Equal("FREQ=DAILY;UNTIL=20260322T130000Z", moved.Rule.ToString());
        Assert.Equal(tenth.AddDays(12), moved.Occurrences(tenth.AddDays(11), tenth.AddDays(14))[^1].Start);
    }

    // An UNTIL is written in whole seconds, so what's read back has to end no earlier than the last start.
    [Theory, InlineData("20270304T140000Z"), InlineData("20270304T090000")]
    public void MoveAll_ShouldKeepTheLastOccurrenceWhenRead_WhenTheNewStartHasAFractionOfASecond(string until)
    {
        var start = At(3, 1, 10).AddSeconds(0.5);

        var moved = Series($"FREQ=DAILY;UNTIL={until}").MoveAll(Start, start, start.AddHours(1));

        var read = moved with { Rule = Recurrence.Parse(moved.Rule.ToString()) };
        Assert.Equal(start.AddDays(3), read.Occurrences(At(3, 1, 0), At(3, 9, 0))[^1].Start);
    }

    [Fact]
    public void MoveAll_ShouldThrow_WhenTheEndComesBeforeTheStart()
    {
        var series = Series("FREQ=DAILY");

        Assert.Throws<ArgumentException>(() => series.MoveAll(Start, At(3, 1, 10), At(3, 1, 9)));
    }

    [Fact]
    public void SplitAt_ShouldEndTheSeriesBeforeAndStartANewOneAtTheNewTime_WhenALaterOccurrenceMoves()
    {
        var series = Series("FREQ=WEEKLY;BYDAY=MO,WE");

        var split = series.SplitAt(At(3, 8, 9), At(3, 8, 11), At(3, 8, 12));

        Assert.Equal("FREQ=WEEKLY;UNTIL=20270303T140000Z;BYDAY=MO,WE", split.Before!.Rule.ToString());
        Assert.Equal((At(3, 8, 11), "FREQ=WEEKLY;BYDAY=MO,WE"),
            (split.Following.Start, split.Following.Rule.ToString()));
        Assert.Equal([At(3, 8, 11), At(3, 10, 11)],
            split.Following.Occurrences(At(3, 8, 0), At(3, 11, 0)).Select(occurrence => occurrence.Start));
    }

    [Fact]
    public void SplitAt_ShouldGiveEachSeriesItsOwnExceptions_WhenTheSeriesHasRemovedAndMovedOccurrences()
    {
        var series = Series("FREQ=DAILY") with
        {
            Exceptions = new()
            {
                Excluded = [At(3, 2, 9), At(3, 5, 9)],
                Changed = new Dictionary<DateTimeOffset, DateTimeOffset>
                {
                    [At(3, 3, 9)] = At(3, 3, 11), [At(3, 4, 9)] = At(3, 4, 15),
                },
            },
        };

        var split = series.SplitAt(At(3, 3, 9), At(3, 3, 10), At(3, 3, 11));

        Assert.Equal([At(3, 2, 9)], split.Before!.Exceptions.Excluded);
        Assert.Empty(split.Before.Exceptions.Changed);
        Assert.Equal([At(3, 5, 10)], split.Following.Exceptions.Excluded);
        var change = Assert.Single(split.Following.Exceptions.Changed);
        Assert.Equal((At(3, 4, 10), At(3, 4, 15)), (change.Key, change.Value));
    }

    [Fact]
    public void SplitAt_ShouldKeepTheLastOccurrence_WhenTheMoveCrossesAClockChangeAndTheEndIsAnInstant()
    {
        // Daily from Friday, March 6, 2026, to 9:00 on the 20th; Saturday's moves to Monday, after the clocks change.
        var start = new DateTimeOffset(2026, 3, 6, 9, 0, 0, TimeSpan.FromHours(-5));
        var series = new RecurrenceSeries(Recurrence.Parse("FREQ=DAILY;UNTIL=20260320T130000Z"), start,
            TimeSpan.FromHours(1), NewYork);
        var monday = new DateTimeOffset(2026, 3, 9, 9, 0, 0, TimeSpan.FromHours(-4));

        var split = series.SplitAt(start.AddDays(1), monday, monday.AddHours(1));

        Assert.Equal("FREQ=DAILY;UNTIL=20260322T130000Z", split.Following.Rule.ToString());
        Assert.Equal(monday.AddDays(13), split.Following.Occurrences(monday.AddDays(12), monday.AddDays(15))[^1].Start);
    }

    [Fact]
    public void SplitAt_ShouldLeaveNothingBefore_WhenTheFirstOccurrenceMoves()
    {
        var split = Series("FREQ=DAILY;COUNT=5").SplitAt(Start, At(3, 1, 10), At(3, 1, 11));

        Assert.Null(split.Before);
        Assert.Equal("FREQ=DAILY;COUNT=5", split.Following.Rule.ToString());
    }
}
