namespace Trailblazor.Tests;

public class TimeAxisTests
{
    // New York's clocks went forward from 2:00 to 3:00 on Sunday, March 8, 2026, and back on Sunday, November 1.
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static TimeAxis Axis(DateOnly first, int days, int minutes = 60) =>
        new(first, days, NewYork, TimeSpan.FromMinutes(minutes));

    [Fact]
    public void SlotOf_ShouldPlaceAnInstantByItsWallTimeInTheZone_WhenGivenAnInstant()
    {
        var axis = Axis(new DateOnly(2026, 3, 9), 3, 30);

        // 14:15 UTC is 10:15 in New York, a day and twenty and a half slots in.
        Assert.Equal(48 + 20.5, axis.SlotOf(new DateTimeOffset(2026, 3, 10, 14, 15, 0, TimeSpan.Zero)));
        Assert.Equal(-2, axis.SlotOf(new DateTimeOffset(2026, 3, 8, 23, 0, 0, TimeSpan.FromHours(-4))));
    }

    [Fact]
    public void SlotOf_ShouldKeepEveryDayTwentyFourHoursOfSlots_WhenTheClocksChange()
    {
        var axis = Axis(new DateOnly(2026, 3, 8), 2);

        Assert.Equal(48, axis.Slots);
        Assert.Equal(3, axis.SlotOf(new DateTimeOffset(2026, 3, 8, 3, 0, 0, TimeSpan.FromHours(-4))));
        Assert.Equal(24, axis.SlotOf(new DateTimeOffset(2026, 3, 9, 0, 0, 0, TimeSpan.FromHours(-4))));
    }

    [Fact]
    public void DateOfAndSlotInDay_ShouldSplitASlotIntoItsDayAndItsSlotOfThatDay_WhenGivenASlot()
    {
        var axis = Axis(new DateOnly(2026, 3, 9), 3, 30);

        Assert.Equal(new DateOnly(2026, 3, 10), axis.DateOf(68));
        Assert.Equal(20, axis.SlotInDay(68));
        Assert.Equal(47, axis.SlotInDay(-1));
    }

    [Fact]
    public void IsSkipped_ShouldMarkOnlyTheSlotsTheClocksSkip_WhenTheClocksGoForward()
    {
        var axis = Axis(new DateOnly(2026, 3, 8), 2, 30);

        Assert.Equal([4, 5], Enumerable.Range(0, axis.Slots).Where(axis.IsSkipped));
    }

    [Fact]
    public void IsOnHour_ShouldMarkTheSlotsThatStartOnTheHour_WhenTheSlotsAreShorterThanAnHour()
    {
        var axis = Axis(new DateOnly(2026, 3, 9), 2, 20);

        Assert.Equal([0, 3, 6], Enumerable.Range(0, 7).Where(axis.IsOnHour));
        Assert.True(axis.IsOnHour(72 + 3));
    }

    [Fact]
    public void DayCells_ShouldCutTheAxisIntoItsDays_WhenCalled()
    {
        var axis = Axis(new DateOnly(2026, 3, 30), 3, 360);

        Assert.Equal([new AxisCell(new DateTime(2026, 3, 30), 0, 4), new AxisCell(new DateTime(2026, 3, 31), 4, 4),
            new AxisCell(new DateTime(2026, 4, 1), 8, 4)], axis.DayCells());
    }

    [Fact]
    public void WorkingSlots_ShouldGiveTheSlotsOfTheWorkingHours_WhenTheyFallInsideSlots()
    {
        var axis = Axis(new DateOnly(2026, 3, 9), 2);

        Assert.Equal((8.5, 17.0), axis.WorkingSlots(new TimeOnly(8, 30), new TimeOnly(17, 0)));
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTheSlotDoesNotDivideADay()
    {
        Assert.Throws<ArgumentException>(() => Axis(new DateOnly(2026, 3, 9), 1, 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => Axis(new DateOnly(2026, 3, 9), 0));
    }
}
