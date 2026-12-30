using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The fixture shows Monday, June 15 to Wednesday from 8:00 to 18:00 in hour slots, so 17 is a day's last slot and 8 the
// next day's first.
[Collection(nameof(PointerDrags))]
public class SchedulerTimelineHoursTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Cell(IPage page, int room, string date, int slot) => page.Locator(
        $"[role=row][data-resource='{room}'] [role=gridcell][data-date='{date}'][data-slot='{slot}']");

    private static ILocator Event(IPage page, string text) => page.Locator($"[data-part=event][data-text='{text}']");

    private async Task<IPage> OpenReadyAsync(string browser, string query = "")
    {
        var page = await OpenAsync(browser, $"/scheduler-timeline-hours{query}");
        await Expect(page.Locator("[role=grid][data-ready]:not([aria-busy])")).ToHaveCountAsync(1);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGoFromADaysLastHourToTheNextDaysFirst_WhenTheHoursBetweenAreLeftOut(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Cell(page, 0, "2026-06-15", 8).FocusAsync();

        await page.Keyboard.PressAsync("End");
        await Expect(Cell(page, 0, "2026-06-15", 17)).ToBeFocusedAsync();
        // A selection stays within its day.
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await Expect(Cell(page, 0, "2026-06-15", 17)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, 0, "2026-06-16", 8)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Home");
        await Expect(Cell(page, 0, "2026-06-16", 8)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(page, 0, "2026-06-15", 17)).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("PageDown");
        await Expect(Cell(page, 0, "2026-06-18", 17)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Event_ShouldMoveToTheNextDaysHours_WhenItsStartOrEndIsMovedPastADaysLast(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var scheduler = page.Tb().Scheduler("Room bookings");

        await scheduler.MoveAsync("Setup", new DateTime(2026, 6, 16, 9, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Tue 09:00 to Tue 10:00");
        await scheduler.DragAsync("Setup", new DateTime(2026, 6, 15, 17, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Mon 17:00 to Mon 18:00");
        await scheduler.ResizeAsync("Setup", new DateTime(2026, 6, 16, 10, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Mon 17:00 to Tue 10:00");
        // Two slots less brings the end back over the night, to the end of Monday's hours.
        await scheduler.ResizeAsync("Setup", new DateTime(2026, 6, 15, 18, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Mon 17:00 to Mon 18:00");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.ResizeAsync("Setup", new DateTime(2026, 6, 15, 20, 0, 0)));
        Assert.Contains("DayStart and DayEnd leave it out", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Event_ShouldMoveByTheHoursShown_WhenItEndsInsideASlotOrStartsAtMidnight(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var scheduler = page.Tb().Scheduler("Room bookings");

        await scheduler.ResizeAsync("Tour", new DateTime(2026, 6, 16, 8, 50, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Tour in Room 5, Mon 16:00 to Tue 08:50");
        await scheduler.ResizeAsync("Tour", new DateTime(2026, 6, 15, 17, 50, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Tour in Room 5, Mon 16:00 to Mon 17:50");
        await scheduler.MoveAsync("Closed", new DateTime(2026, 6, 16, 9, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Closed in Room 4, Tue 09:00 to Wed 09:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timeline_ShouldLeaveOutTheHoursTheSameWay_WhenRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Locator(".tb-scheduler").EvaluateAsync("scheduler => { scheduler.dir = 'rtl'; }");
        var scheduler = page.Tb().Scheduler("Room bookings");

        await scheduler.MoveAsync("Setup", new DateTime(2026, 6, 16, 9, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Tue 09:00 to Tue 10:00");
        await scheduler.DragAsync("Setup", new DateTime(2026, 6, 15, 17, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Mon 17:00 to Mon 18:00");

        var cell = await ScrollToTuesdayAsync(page);
        var before = (await cell.BoundingBoxAsync())!.X;
        await page.GetByRole(AriaRole.Button, new() { Name = "Book Room 2 at 5:00" }).ClickAsync();
        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-slot", "5");
        Assert.Equal(before, (await cell.BoundingBoxAsync())!.X, 1.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task End_ShouldFollowThePointerAndSayItsTime_WhenDraggedOverTheHoursLeftOut(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var setup = Event(page, "Setup");
        await Cell(page, 0, "2026-06-16", 12).ScrollIntoViewIfNeededAsync();
        var edge = (await setup.Locator("[data-part=resize]").BoundingBoxAsync())!;
        var slot = (await page.Locator("[data-slot-head]").First.BoundingBoxAsync())!.Width;
        var width = (await setup.BoundingBoxAsync())!.Width;
        var (x, y) = (edge.X + edge.Width / 2, edge.Y + edge.Height / 2);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + slot, y, new() { Steps = 5 });
        await Expect(setup).ToHaveAttributeAsync("data-drop-time", TimeText(18));
        await page.Mouse.MoveAsync(x + 3 * slot, y, new() { Steps = 5 });
        await Expect(setup).ToHaveAttributeAsync("data-drop-time", TimeText(10));
        Assert.Equal(width + 3 * slot, (await setup.BoundingBoxAsync())!.Width, 1.5);
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Setup in Room 0, Mon 16:00 to Tue 10:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task View_ShouldKeepItsTimeAndTheCellItsFocus_WhenAnEventAddsHoursToTheDays(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cell = await ScrollToTuesdayAsync(page);
        await cell.FocusAsync();
        var before = (await cell.BoundingBoxAsync())!.X;

        // A click from a script leaves focus in the grid, as a live update would.
        await page.GetByRole(AriaRole.Button, new() { Name = "Book Room 2 at 5:00" })
            .EvaluateAsync("button => button.click()");

        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-slot", "5");
        await Expect(cell).ToBeFocusedAsync();
        Assert.Equal(before, (await cell.BoundingBoxAsync())!.X, 1.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task View_ShouldKeepItsTime_WhenAnEventLeavesAndTheHoursItAddedGoWithTheLastDayInView(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.SetViewportSizeAsync(700, 700);
        await page.GetByRole(AriaRole.Button, new() { Name = "Book Room 2 at 5:00" }).ClickAsync();
        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-slot", "5");
        // Wednesday from 8:00, past the end of the timeline once each day is three slots shorter.
        await page.Locator("[data-part=scroll]").EvaluateAsync("scroller => { scroller.scrollLeft = 29 * scroller"
            + ".querySelector('[data-slot-head]').getBoundingClientRect().width; }");
        var noon = Cell(page, 3, "2026-06-17", 12);
        await Expect(noon).ToBeInViewportAsync();
        var before = (await noon.BoundingBoxAsync())!.X;

        await page.GetByRole(AriaRole.Button, new() { Name = "Cancel Room 2" }).ClickAsync();

        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-slot", "8");
        Assert.Equal(before, (await noon.BoundingBoxAsync())!.X, 1.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task View_ShouldKeepItsTime_WhenARowScrolledIntoViewLoadsAnEarlierEvent(string browser)
    {
        var page = await OpenReadyAsync(browser, "?provider=true");
        var before = (await (await ScrollToTuesdayAsync(page)).BoundingBoxAsync())!.X;

        await page.Locator("[data-part=scroll]").EvaluateAsync("scroller => { scroller.scrollTop = 1e6; }");

        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-slot", "5");
        Assert.Equal(before, (await Cell(page, 39, "2026-06-16", 12).BoundingBoxAsync())!.X, 1.5);
        await page.Locator("[data-part=scroll]").EvaluateAsync("scroller => { scroller.scrollTop = 0; }");
        // The period keeps the hours, though the rows drawn have no early event now.
        await Expect(Cell(page, 0, "2026-06-16", 12)).ToHaveCountAsync(1);
        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-slot", "5");
    }

    // Narrows the page and scrolls it so the view starts on Tuesday morning, and returns a cell at noon that day.
    private static async Task<ILocator> ScrollToTuesdayAsync(IPage page)
    {
        await page.SetViewportSizeAsync(700, 700);
        await page.Locator("[data-part=scroll]").EvaluateAsync(
            "scroller => { scroller.scrollLeft = getComputedStyle(scroller).direction === 'rtl' ? -600 : 600; }");
        var noon = Cell(page, 3, "2026-06-16", 12);
        await Expect(noon).ToBeInViewportAsync();
        return noon;
    }

    // The time as the scheduler writes it in the host's culture, which on CI is the invariant culture.
    private static string TimeText(int hour) => new TimeOnly(hour, 0).ToString("t", CultureInfo.CurrentCulture);
}
