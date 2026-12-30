namespace Trailblazor.Tests;

public class SchedulerTimelineLayoutTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    // Monday, March 9, 2026, for two days of hour slots.
    private static readonly TimeAxis Axis = new(new DateOnly(2026, 3, 9), 2, NewYork, TimeSpan.FromHours(1));

    private sealed record Booking(string Title, int Room, DateTimeOffset Start, DateTimeOffset End,
        bool AllDay = false);

    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 3, day, hour, minute, 0, TimeSpan.FromHours(-4));

    private static (int First, int Last) Hours(params Booking[] bookings) => SchedulerTimelineLayout.Hours(bookings, Axis,
        (8, 17), booking => booking.Room, booking => booking.Start, booking => booking.End, booking => booking.AllDay);

    private static TimelinePlacement<Booking> Place(int rows, params Booking[] bookings) =>
        PlaceOn(Axis, rows, bookings);

    private static TimelinePlacement<Booking> PlaceOn(TimeAxis axis, int rows, params Booking[] bookings) =>
        SchedulerTimelineLayout.Place(bookings, axis, rows, booking => booking.Room, booking => booking.Start,
            booking => booking.End, booking => booking.AllDay);

    private static (string, int, double, double, int) Bar(TimelineEvent<Booking> bar) =>
        (bar.Item.Title, bar.Row, bar.From, bar.To, bar.Lane);

    [Fact]
    public void Place_ShouldPutEachEventInItsResourcesRowFromItsStartToItsEnd_WhenEventsAreTimed()
    {
        var placement = Place(2, new("Planning", 0, At(9, 9), At(9, 10, 30)), new("Review", 1, At(10, 13), At(10, 14)),
            new("Nowhere", -1, At(9, 9), At(9, 10)));

        Assert.Equal([("Planning", 0, 9, 10.5, 0)], placement.Rows[0].Select(Bar));
        Assert.Equal([("Review", 1, 37, 38, 0)], placement.Rows[1].Select(Bar));
        Assert.Equal(2, placement.Rows.Count);
    }

    [Fact]
    public void Place_ShouldStackOverlappingEventsInLanesAndCountThoseHidden_WhenARowOverflows()
    {
        var placement = Place(2, new("A", 0, At(9, 9), At(9, 12)), new("B", 0, At(9, 9), At(9, 10)),
            new("C", 0, At(9, 9, 30), At(9, 11)), new("D", 0, At(9, 13), At(9, 14)));

        Assert.Equal([("A", 0, 9, 12, 0), ("B", 0, 9, 10, 1), ("C", 0, 9.5, 11, 2), ("D", 0, 13, 14, 0)],
            placement.Rows[0].OrderBy(bar => bar.Item.Title).Select(Bar));
        Assert.Equal(new Dictionary<(int, int), int> { [(0, 9)] = 1, [(0, 10)] = 1 }, placement.Hidden.ToDictionary());
    }

    [Fact]
    public void Place_ShouldCutABarToTheAxisAndSayItGoesOn_WhenAnEventRunsPastAnEnd()
    {
        var placement = Place(2, new("Overnight", 0, At(8, 20), At(9, 2)), new("Late", 0, At(10, 23), At(11, 3)),
            new("Before", 0, At(7, 9), At(7, 10)));

        var bars = placement.Rows[0].OrderBy(bar => bar.From).ToList();
        Assert.Equal([("Overnight", 0, 0, 2, 0), ("Late", 0, 47, 48, 0)], bars.Select(Bar));
        Assert.True(bars[0].Continues && !bars[0].GoesOn);
        Assert.True(bars[1].GoesOn && !bars[1].Continues);
    }

    [Fact]
    public void Hours_ShouldWidenToEveryTimeAnEventStartsOrEndsAt_WhenGivenEventsInThePeriod()
    {
        Assert.Equal((8, 17), Hours(new Booking("Within", 0, At(9, 8), At(9, 18))));
        // The night between is left out, since the booking neither starts nor ends in it.
        Assert.Equal((8, 17), Hours(new Booking("Over the night", 0, At(9, 10), At(10, 12))));
        Assert.Equal((5, 17), Hours(new Booking("Ends early", 0, At(9, 10), At(10, 5, 30))));
        Assert.Equal((8, 23), Hours(new Booking("Ends at midnight", 0, At(9, 10), At(10, 0))));
        Assert.Equal((5, 22), Hours(new Booking("Night shift", 0, At(9, 22), At(10, 6))));
        Assert.Equal((8, 20), Hours(new Booking("A moment", 0, At(9, 20), At(9, 20))));
    }

    [Fact]
    public void Hours_ShouldStayAsGiven_WhenEventsFillWholeDaysOrAreNotInThePeriodOrARow()
    {
        Assert.Equal((8, 17), Hours(new("Midnight to midnight", 0, At(9, 0), At(10, 0)),
            new("All day", 0, At(9, 0), At(9, 5), true), new("Nowhere", -1, At(9, 5), At(9, 6)),
            new("The day before", 0, At(8, 5), At(8, 6)), new("From before to after", 0, At(8, 5), At(12, 6))));
    }

    [Fact]
    public void Place_ShouldRunABarFromOneDaysHoursIntoTheNextDays_WhenTheAxisLeavesOutTheNight()
    {
        var axis = new TimeAxis(new DateOnly(2026, 3, 9), 2, NewYork, TimeSpan.FromHours(1), (8, 17));
        var placement = PlaceOn(axis, 2, new("Exhibit", 0, At(9, 16), At(10, 9)), new("Ends late", 1, At(9, 17, 45),
            At(9, 17, 50)), new("From the night before", 2, At(8, 20), At(9, 9)), new("Into the night after", 3,
            At(10, 17), At(11, 3)), new("The night before", 4, At(8, 20), At(8, 22)));

        Assert.Equal([("Exhibit", 0, 8, 11, 0)], placement.Rows[0].Select(Bar));
        // A short bar stays in its own day, rather than showing in the next one's first hour.
        Assert.Equal([("Ends late", 1, 9.5, 10, 0)], placement.Rows[1].Select(Bar));
        Assert.Equal((0, 1, true, false), placement.Rows[2].Select(bar =>
            (bar.From, bar.To, bar.Continues, bar.GoesOn)).Single());
        Assert.Equal((19, 20, false, true), placement.Rows[3].Select(bar =>
            (bar.From, bar.To, bar.Continues, bar.GoesOn)).Single());
        Assert.Empty(placement.Rows[4]);
    }

    [Fact]
    public void Place_ShouldShowAShortBarInTheLastDayItReaches_WhenItRunsOverMidnightOrTheNightLeftOut()
    {
        var short24 = Place(2, new Booking("Into the first day", 0, At(8, 23, 50), At(9, 0, 10)));
        Assert.Equal((0, 0.33), (short24.Rows[0].Single().From, Math.Round(short24.Rows[0].Single().To, 2)));

        var axis = new TimeAxis(new DateOnly(2026, 3, 9), 2, NewYork, TimeSpan.FromHours(1), (8, 17));
        var placement = PlaceOn(axis, 2, new("Into the first morning", 0, At(8, 17, 54), At(9, 8, 6)),
            new("Over the night", 1, At(9, 17, 54), At(10, 8, 6)), new("From the last evening", 2, At(10, 17, 54),
            At(11, 8, 6)), new("In the first evening", 3, At(9, 20), At(9, 21)), new("In the last evening", 4,
            At(10, 20), At(11, 3)));

        Assert.Equal([(0, 0.4), (9.9, 10.4), (19.5, 20), (9.5, 10), (19.5, 20)], Enumerable.Range(0, 5).Select(row =>
            (Math.Round(placement.Rows[row].Single().From, 2), Math.Round(placement.Rows[row].Single().To, 2))));
    }

    [Fact]
    public void Place_ShouldCoverWholeDaysAsWritten_WhenAnEventIsAllDay()
    {
        var day = new DateTimeOffset(2026, 3, 10, 0, 0, 0, TimeSpan.Zero);
        var placement = Place(2, new("Offsite", 0, day, day.AddDays(1), true), new("Point", 1, At(9, 9), At(9, 9)));

        Assert.Equal([("Offsite", 0, 24, 48, 0)], placement.Rows[0].Select(Bar));
        Assert.Equal([("Point", 1, 9, 9.5, 0)], placement.Rows[1].Select(Bar));
    }
}
