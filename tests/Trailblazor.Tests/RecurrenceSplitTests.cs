namespace Trailblazor.Tests;

public class RecurrenceSplitTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static readonly DateTimeOffset Start = new(2027, 3, 1, 9, 0, 0, TimeSpan.FromHours(-5));

    [Fact]
    public void Split_ShouldEndTheOldSeriesAtTheLastOccurrenceBefore_WhenTheRuleHasNoEnd()
    {
        var recurrence = Recurrence.Parse("FREQ=WEEKLY;BYDAY=MO,WE");
        var at = Start.AddDays(7);

        var split = recurrence.Split(Start, NewYork, at);

        Assert.Equal("FREQ=WEEKLY;UNTIL=20270303T140000Z;BYDAY=MO,WE", split.Before!.ToString());
        Assert.Equal("FREQ=WEEKLY;BYDAY=MO,WE", split.Following.ToString());
        Assert.Equal(at, split.FollowingStart);
    }

    [Fact]
    public void Split_ShouldKeepTheLastOccurrenceBeforeOnceTheRuleIsWritten_WhenTheStartHasPartOfASecond()
    {
        var start = Start.AddMilliseconds(250);

        var split = Recurrence.Parse("FREQ=DAILY").Split(start, NewYork, start.AddDays(3));

        Assert.Equal("FREQ=DAILY;UNTIL=20270303T140001Z", split.Before!.ToString());
        var read = Recurrence.Parse(split.Before.ToString());
        Assert.Equal(3, read.Occurrences(start, NewYork, start, start.AddDays(9)).Count);
    }

    [Fact]
    public void Split_ShouldShareTheCountOut_WhenTheRuleHasOne()
    {
        var recurrence = Recurrence.Parse("FREQ=DAILY;COUNT=10");

        var split = recurrence.Split(Start, NewYork, Start.AddDays(3));

        Assert.Equal("FREQ=DAILY;COUNT=3", split.Before!.ToString());
        Assert.Equal("FREQ=DAILY;COUNT=7", split.Following.ToString());
    }

    [Fact]
    public void Split_ShouldKeepTheEndInTheNewSeries_WhenTheRuleHasAnUntil()
    {
        var recurrence = Recurrence.Parse("FREQ=DAILY;UNTIL=20270331T235959Z");

        var split = recurrence.Split(Start, NewYork, Start.AddDays(3));

        Assert.Equal("FREQ=DAILY;UNTIL=20270331T235959Z", split.Following.ToString());
    }

    [Fact]
    public void Split_ShouldLeaveNothingBefore_WhenSplitAtTheFirstOccurrence()
    {
        var split = Recurrence.Parse("FREQ=DAILY;COUNT=4").Split(Start, NewYork, Start);

        Assert.Null(split.Before);
        Assert.Equal("FREQ=DAILY;COUNT=4", split.Following.ToString());
    }

    [Theory]
    [InlineData(-24)]
    [InlineData(1)]
    [InlineData(72)]
    public void Split_ShouldThrow_WhenTheTimeIsntAnOccurrence(int hours)
    {
        var recurrence = Recurrence.Parse("FREQ=DAILY;COUNT=3");

        Assert.Throws<ArgumentException>(() => recurrence.Split(Start, NewYork, Start.AddHours(hours)));
    }

    [Fact]
    public void Split_ShouldShareTheExceptionsOutByTheirOriginalStarts_WhenGivenSome()
    {
        var at = Start.AddDays(5);
        var exceptions = new RecurrenceExceptions
        {
            Excluded = [Start.AddDays(2), Start.AddDays(7)],
            Changed = new Dictionary<DateTimeOffset, DateTimeOffset>
            {
                [Start] = Start.AddDays(6),
                [at] = at.AddHours(2),
            },
        };

        var split = Recurrence.Parse("FREQ=DAILY").Split(Start, NewYork, at, exceptions);

        Assert.Equal([Start.AddDays(2)], split.BeforeExceptions.Excluded);
        Assert.Equal([Start], split.BeforeExceptions.Changed.Keys);
        Assert.Equal([Start.AddDays(7)], split.FollowingExceptions.Excluded);
        Assert.Equal([at], split.FollowingExceptions.Changed.Keys);
    }

    [Fact]
    public void Split_ShouldKeepTheSeriesTime_WhenSplitAtAnOccurrenceTheGapMoved()
    {
        var start = new DateTimeOffset(2026, 3, 1, 2, 30, 0, TimeSpan.FromHours(-5));
        var moved = new DateTimeOffset(2026, 3, 8, 3, 30, 0, TimeSpan.FromHours(-4));
        var end = new DateTimeOffset(2026, 3, 11, 0, 0, 0, TimeSpan.FromHours(-4));

        var split = Recurrence.Parse("FREQ=DAILY").Split(start, NewYork, moved);

        Assert.Equal(new DateTime(2026, 3, 8, 2, 30, 0), split.FollowingStart.DateTime);
        Assert.Equal(moved, split.FollowingStart);
        Assert.Equal([moved, new(2026, 3, 9, 2, 30, 0, TimeSpan.FromHours(-4)), new(2026, 3, 10, 2, 30, 0,
            TimeSpan.FromHours(-4))], Starts(split.Following, split.FollowingStart, end));
        Assert.Equal("FREQ=DAILY;UNTIL=20260307T073000Z", split.Before!.ToString());
        Assert.Equal(start.AddDays(6), Starts(split.Before, start, end)[^1]);
    }

    // The two series together repeat as the one did, across a change of the clocks on March 14, 2027.
    [Theory]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,WE,FR", 9)]
    [InlineData("FREQ=WEEKLY;INTERVAL=2;BYDAY=TU,SU;WKST=SU", 3)]
    [InlineData("FREQ=MONTHLY;COUNT=12;BYDAY=MO,TU,WE,TH,FR;BYSETPOS=-2", 5)]
    [InlineData("FREQ=MONTHLY;INTERVAL=2;BYDAY=1MO,-1FR", 4)]
    [InlineData("FREQ=YEARLY;COUNT=8;BYMONTH=3,6;BYDAY=2SU", 3)]
    public void Split_ShouldGiveTheSameOccurrencesBetweenTheTwo_WhenSplitPartWay(string rule, int index)
    {
        var recurrence = Recurrence.Parse(rule);
        var end = Start.AddYears(8);
        var all = Starts(recurrence, Start, end);
        var at = all[index];

        var split = recurrence.Split(Start, NewYork, at);

        Assert.Equal(all, Starts(split.Before!, Start, end).Concat(Starts(split.Following, at, end)));
    }

    private static List<DateTimeOffset> Starts(Recurrence recurrence, DateTimeOffset start, DateTimeOffset end) =>
        [.. recurrence.Occurrences(start, NewYork, start, end).Select(occurrence => occurrence.Start)];
}
