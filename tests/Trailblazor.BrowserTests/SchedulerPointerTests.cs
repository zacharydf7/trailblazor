namespace Trailblazor.BrowserTests;

public class SchedulerPointerTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EventTitle_ShouldShowWholeInATooltip_WhenItDoesntFitItsEvent(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        ILocator Title(string text) =>
            page.Locator($"[data-part=event][data-text='{text}'] > .tb-scheduler__event-text");
        var cut = Title("Ranger meet-and-greet");
        var tooltip = page.Locator("[role=grid] [data-part=tooltip]");
        Assert.True(await cut.EvaluateAsync<bool>("text => text.scrollWidth > text.clientWidth"));

        await cut.HoverAsync();
        await Expect(tooltip)
            .ToHaveTextAsync($"Ranger meet-and-greet, {new TimeOnly(9, 30):t} to {new TimeOnly(10, 0):t}");
        await Expect(tooltip).ToBeVisibleAsync();

        // The event's time has the same tooltip, so it stays as the pointer goes there.
        await cut.Locator("+ .tb-scheduler__event-time").HoverAsync();
        Assert.Null(await tooltip.GetAttributeAsync("data-hiding"));

        // An event whose title and time fit has none.
        Assert.False(await Title("Night sky talk").EvaluateAsync<bool>("text => text.scrollWidth > text.clientWidth"));
        await Title("Night sky talk").HoverAsync();
        await Expect(tooltip).ToHaveCountAsync(0);

        // The keys show it too. The first Escape only hides it, and the next leaves the event.
        await page.Mouse.MoveAsync(0, 0);
        await cut.Locator("..").FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(cut.Locator("..")).ToBeFocusedAsync();
        // One that is fading out is still visible, but no longer open.
        await Expect(page.Locator("[role=grid] [data-part=tooltip]:popover-open")).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToHaveCountAsync(0);
        await Expect(cut.Locator("..")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(cut.Locator("..")).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EventTime_ShouldShowWithTheTitleInATooltip_WhenOnlyItDoesntFitItsEvent(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        var talk = page.Locator("[data-part=event][data-text='Night sky talk']");
        var time = talk.Locator("> .tb-scheduler__event-time");
        await time.EvaluateAsync("time => time.style.letterSpacing = '1em'");
        Assert.True(await time.EvaluateAsync<bool>("time => time.scrollWidth > time.clientWidth"));
        var tooltip = talk.Locator("[data-part=tooltip]:popover-open");

        await time.HoverAsync();
        await Expect(tooltip).ToHaveTextAsync($"Night sky talk, {new TimeOnly(20, 0):t} to {new TimeOnly(21, 30):t}");

        await page.Mouse.MoveAsync(0, 0);
        await Expect(tooltip).ToHaveCountAsync(0);
        await Cell(page, "2026-06-17", 40).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(talk).ToBeFocusedAsync();
        await Expect(tooltip).ToHaveTextAsync($"Night sky talk, {new TimeOnly(20, 0):t} to {new TimeOnly(21, 30):t}");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldOnlyHideTheTooltip_WhenThePointerIsOnAnotherEvent(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        var tooltip = page.Locator("[role=grid] [data-part=tooltip]");
        var focused = page.Locator("[data-part=event][data-text='Night sky talk']");
        await focused.FocusAsync();
        await page.Locator("[data-part=event][data-text='Ranger meet-and-greet'] > .tb-scheduler__event-text")
            .HoverAsync();
        await Expect(tooltip).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToHaveCountAsync(0);
        await Expect(focused).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(focused).Not.ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EventTitle_ShouldShowNoTooltip_WhenOnlyItsLineIsTallerThanItsBox(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        // Many apps set a line height of 1.5, which leaves a half-hour event too little room for its two lines.
        await page.EvaluateAsync("() => document.body.style.lineHeight = '1.5'");
        var title = page.Locator("[data-part=event][data-text='Trail crew briefing'] > .tb-scheduler__event-text");
        Assert.True(await title.EvaluateAsync<bool>(
            "text => text.scrollWidth <= text.clientWidth && text.scrollHeight > text.clientHeight"));

        await title.HoverAsync();

        await Expect(title.Locator("[data-part=tooltip]")).ToHaveCountAsync(0);

        // Much shorter slots cut into its letters.
        await page.Mouse.MoveAsync(0, 0);
        await page.EvaluateAsync(
            "() => document.documentElement.style.setProperty('--tb-scheduler-slot-height', '1.5rem')");
        await title.HoverAsync();
        await Expect(title.Locator("[data-part=tooltip]")).ToBeVisibleAsync();
    }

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
