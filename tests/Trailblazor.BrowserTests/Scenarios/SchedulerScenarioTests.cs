using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class SchedulerScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangerStation_ShouldSaySelectedAndOpenedBookings_WhenATimeIsSelectedAndABookingOpened(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        var bookings = page.Tb().Scheduler("Ranger station bookings");

        // SelectAsync takes wall times in the scheduler's zone, here the park's, and selects them with the keys.
        await bookings.SelectAsync(new DateTime(2026, 6, 16, 9, 0, 0), new DateTime(2026, 6, 16, 10, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, 9:00 AM to 10:00 AM");

        await bookings.OpenEventAsync("Night sky talk");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Night sky talk");

        await bookings.GoToAsync(new DateOnly(2026, 6, 24));
        Assert.Contains(new DateOnly(2026, 6, 24), await bookings.DaysAsync());
        Assert.Empty(await bookings.EventsAsync());
    }
}
