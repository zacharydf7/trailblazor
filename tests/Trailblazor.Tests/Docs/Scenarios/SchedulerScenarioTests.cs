using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class SchedulerScenarioTests : BunitContext
{
    public SchedulerScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task RangerStation_ShouldSaySelectedAndOpenedBookings_WhenATimeIsSelectedAndABookingOpened()
    {
        var cut = Render<SchedulerExample>();
        var bookings = cut.Tb().Scheduler("Ranger station bookings");

        // SelectAsync takes wall times in the scheduler's zone, here the park's.
        await bookings.SelectAsync(new DateTime(2026, 6, 16, 9, 0, 0), new DateTime(2026, 6, 16, 10, 0, 0));
        Assert.Equal("Selected: Tue Jun 16, 9:00 AM to 10:00 AM", cut.Find("output").TextContent);

        await bookings.OpenEventAsync("Night sky talk");
        Assert.Equal("Open: Night sky talk", cut.Find("output").TextContent);

        await bookings.GoToAsync(new DateOnly(2026, 6, 24));
        Assert.Contains(new DateOnly(2026, 6, 24), bookings.Days);
        Assert.Empty(bookings.Events);
    }
}
