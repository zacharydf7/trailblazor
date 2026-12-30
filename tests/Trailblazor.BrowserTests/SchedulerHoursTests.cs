using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The example shows Sunday to Thursday from 8:00 to 18:00 in half-hour slots: slot 16 is the first and slot 35 the
// last. The week after shows from 6:00, slot 12, for an early event.
[Collection(nameof(PointerDrags))]
public class SchedulerHoursTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Cell(IPage page, string date, int slot) =>
        page.Locator($"[role=gridcell][data-date='{date}'][data-slot='{slot}']");

    private static ILocator Event(IPage page, string text) => page.Locator($"[data-part=event][data-text='{text}']");

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/hours");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldStayWithinTheHoursAndSkipTheDaysOff_WhenTheDayAndTheWeekAreShortened(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Cell(page, "2026-06-18", 16).FocusAsync();

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Cell(page, "2026-06-18", -1)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Cell(page, "2026-06-18", 16)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Cell(page, "2026-06-18", 35)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Home");
        await Expect(Cell(page, "2026-06-18", 16)).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, "2026-06-21", 16)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Cell(page, "2026-06-21", 12)).ToBeFocusedAsync();
        // The week before doesn't show 6:00, so focus goes to the first slot it shows.
        await page.Keyboard.PressAsync("PageUp");
        await Expect(Cell(page, "2026-06-14", 16)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickedUpEvent_ShouldStopAtTheLastSlotShown_WhenMovedDownWithTheKeys(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var trotting = Event(page, "Trotting");
        await trotting.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        for (var press = 0; press < 12; press++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await Expect(trotting).ToHaveAttributeAsync("data-drop-time", TimeText(17, 30));
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Trotting is on Mon Jun 15, 5:30 PM");
        await Expect(Cell(page, "2026-06-15", 35).Locator("[data-text=Trotting]")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizedEvent_ShouldSayWhenItEnds_WhenItsEndIsDraggedToTheEndOfTheDay(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var trotting = Event(page, "Trotting");
        var last = Cell(page, "2026-06-15", 35);
        await last.ScrollIntoViewIfNeededAsync();
        await trotting.HoverAsync();
        await trotting.Locator("[data-part=resize]").HoverAsync();

        await page.Mouse.DownAsync();
        await last.HoverAsync(new() { Force = true });

        // The end of the last slot has no row of its own.
        await Expect(trotting).ToHaveAttributeAsync("data-drop-time", TimeText(18, 0));
        await page.Mouse.UpAsync();
        await Expect(trotting).ToHaveAttributeAsync("data-end-slot", "36");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldDropTheEventAtTheTimeUnderThePointer_WhenTheDayStartsLater(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Scheduler("Riding lessons").DragAsync("Trail ride", new DateTime(2026, 6, 16, 11, 30, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Trail ride is on Tue Jun 16, 11:30 AM");
        await Expect(Cell(page, "2026-06-16", 23).Locator("[data-text='Trail ride']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldStopTheEventAtTheFirstSlotShown_WhenItIsHeldByItsEnd(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var ride = Event(page, "Trail ride");
        await ride.ScrollIntoViewIfNeededAsync();
        // The ride is from 10:00 to 12:00, so this holds it an hour and a half after its start.
        var box = (await ride.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + 10, box.Y + box.Height * 7 / 8);

        await page.Mouse.DownAsync();
        await Cell(page, "2026-06-16", 16).HoverAsync(new() { Force = true });

        await Expect(ride).ToHaveAttributeAsync("data-drop-time", TimeText(8, 0));
        await page.Mouse.UpAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Trail ride is on Tue Jun 16, 8:00 AM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageDown_ShouldKeepTheSlot_WhenTheEventsThatShowItLoadAfterThePeriodDoes(string browser)
    {
        var page = await OpenAsync(browser, "/scheduler-hours");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Cell(page, "2026-06-15", 12).FocusAsync();

        await page.Keyboard.PressAsync("PageDown");

        await Expect(Cell(page, "2026-06-16", 12)).ToBeFocusedAsync();
        // The day after has no early event, so its first slot keeps focus once its events have loaded.
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Cell(page, "2026-06-17", 16)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Focus_ShouldGoToTheNearestSlotShown_WhenItsHourIsNoLongerShown(string browser)
    {
        var page = await OpenAsync(browser, "/scheduler-hours");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Cell(page, "2026-06-15", 13).FocusAsync();

        // A click from a script leaves focus in the grid, as a live update would.
        await page.GetByRole(AriaRole.Button, new() { Name = "Cancel early walks" })
            .EvaluateAsync("button => button.click()");

        await Expect(Cell(page, "2026-06-15", 13)).ToHaveCountAsync(0);
        await Expect(Cell(page, "2026-06-15", 16)).ToBeFocusedAsync();
    }

    // The time as the scheduler writes it in the host's culture, which on CI is the invariant culture.
    private static string TimeText(int hour, int minute) =>
        new TimeOnly(hour, minute).ToString("t", CultureInfo.CurrentCulture);
}
