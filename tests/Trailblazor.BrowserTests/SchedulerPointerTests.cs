namespace Trailblazor.BrowserTests;

public class SchedulerPointerTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Cell(IPage page, string date, int slot) =>
        page.Locator($"[role=gridcell][data-date='{date}'][data-slot='{slot}']");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldSelectTheSlotsCrossed_WhenTheMouseDragsDownADay(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        var (from, to) = (Cell(page, "2026-06-17", 26), Cell(page, "2026-06-17", 29));
        await from.ScrollIntoViewIfNeededAsync();

        await from.HoverAsync();
        await page.Mouse.DownAsync();
        await to.HoverAsync();
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Wed Jun 17, 1:00 PM to 3:00 PM");
        await Expect(page.Locator("[role=gridcell][aria-selected=true]")).ToHaveCountAsync(4);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldSelectTheSlotsUnderThePointer_WhenItCrossesAnEvent(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Cell(page, "2026-06-16", 18).ScrollIntoViewIfNeededAsync();
        // The school group's walk, 9:30 to 12:00, covers the left of 11:00's slot.
        var under = (await Cell(page, "2026-06-16", 22).BoundingBoxAsync())!;

        await Cell(page, "2026-06-16", 18).HoverAsync();
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(under.X + 4, under.Y + under.Height / 2, new() { Steps = 4 });
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, 9:00 AM to 11:30 AM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Click_ShouldSelectTheSlot_WhenADragWasReleasedOutsideTheGrid(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Cell(page, "2026-06-17", 26).ScrollIntoViewIfNeededAsync();

        await Cell(page, "2026-06-17", 26).HoverAsync();
        await page.Mouse.DownAsync();
        await Cell(page, "2026-06-17", 27).HoverAsync();
        await page.Mouse.MoveAsync(2, 2);
        await page.Mouse.UpAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Wed Jun 17, 1:00 PM to 2:00 PM");

        await Cell(page, "2026-06-18", 20).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 18, 10:00 AM to 10:30 AM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Click_ShouldSelectOneSlotOrADay_WhenASlotOrAnAllDayCellIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);

        await Cell(page, "2026-06-18", 20).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 18, 10:00 AM to 10:30 AM");
        await Cell(page, "2026-06-18", -1).ClickAsync(new() { Position = new() { X = 4, Y = 4 } });
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 18, all day");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Click_ShouldOpenTheEventAndSelectNoSlot_WhenAnEventIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);

        await page.GetByRole(AriaRole.Button, new() { Name = "Bridge inspection", Exact = false }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Bridge inspection");
        await Expect(page.Locator("[role=gridcell][aria-selected=true]")).ToHaveCountAsync(0);
    }
}
