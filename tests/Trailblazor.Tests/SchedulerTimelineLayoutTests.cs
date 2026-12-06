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

    private static TimelinePlacement<Booking> Place(int rows, params Booking[] bookings) =>
        SchedulerTimelineLayout.Place(bookings, Axis, rows, booking => booking.Room, booking => booking.Start,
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
    public void Place_ShouldCoverWholeDaysAsWritten_WhenAnEventIsAllDay()
    {
        var day = new DateTimeOffset(2026, 3, 10, 0, 0, 0, TimeSpan.Zero);
        var placement = Place(2, new("Offsite", 0, day, day.AddDays(1), true), new("Point", 1, At(9, 9), At(9, 9)));

        Assert.Equal([("Offsite", 0, 24, 48, 0)], placement.Rows[0].Select(Bar));
        Assert.Equal([("Point", 1, 9, 9.5, 0)], placement.Rows[1].Select(Bar));
    }
}
