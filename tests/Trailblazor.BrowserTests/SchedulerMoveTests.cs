using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

[Collection(nameof(PointerDrags))]
public class SchedulerMoveTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Example = "/examples/scheduler/moving";

    protected override bool HoldsTheMouse => true;

    private static ILocator Event(IPage page, string text) => page.Locator($"[data-part=event][data-text='{text}']");

    private static ILocator Cell(IPage page, string date, int slot) =>
        page.Locator($"[role=gridcell][data-date='{date}'][data-slot='{slot}']");

    private static async Task<IPage> ReadyAsync(IPage page)
    {
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        return page;
    }

    // Scrolls the grid so the element sits just under the sticky row of day headers, and waits for the scroll event,
    // which WebKit fires a frame later, and which would close a menu opened in between.
    private static Task ScrollNearTopAsync(ILocator element) => element.EvaluateAsync("element => { "
        + "const scroller = element.closest('[data-part=scroll]'); const before = scroller.scrollTop; "
        + "scroller.scrollTop += element.getBoundingClientRect().top - scroller.getBoundingClientRect().top - 150; "
        + "return scroller.scrollTop === before ? null "
        + ": new Promise(resolve => scroller.addEventListener('scroll', resolve, { once: true })); }");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldMoveTheEventWithTheKeysAndFocusItAgain_WhenPickedUpAndDropped(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Climbing wall bookings").MoveAsync("Youth team", new DateTime(2026, 6, 17, 18, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Youth team to Wed Jun 17, 6:00 PM to 7:30 PM");
        await Expect(Cell(page, "2026-06-17", 36).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
        // The app saved a new booking, so the event is focused again by its text on the day it moved to.
        await FocusedAsync(Event(page, "Youth team"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeAsync_ShouldMoveTheEndWithShiftAndTheArrows_WhenPickedUp(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Climbing wall bookings").ResizeAsync("Youth team",
            new DateTime(2026, 6, 16, 18, 30, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Resized Youth team to Tue Jun 16, 4:00 PM to 6:30 PM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldPutTheEventBack_WhenItWasPickedUpAndMoved(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var youth = Event(page, "Youth team");
        await youth.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(youth).ToHaveAttributeAsync("data-moving", "");
        // The time as the scheduler writes it in the host's culture, which on CI is the invariant culture.
        var halfPastFour = new TimeOnly(16, 30).ToString("t", CultureInfo.CurrentCulture);
        await Expect(youth).ToHaveAttributeAsync("data-drop-time", halfPastFour);
        await page.Keyboard.PressAsync("Escape");

        await Expect(page.Locator("[data-moving], [data-picked], [data-drop-time]")).ToHaveCountAsync(0);
        await Expect(Cell(page, "2026-06-16", 32).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
        await Expect(page.Locator("output")).ToHaveTextAsync("");
        await FocusedAsync(youth);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldMoveTheEventWhereItIsDropped_WhenDraggedToAnotherDayAndTime(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        await ScrollNearTopAsync(Event(page, "Youth team"));

        await page.Tb().Scheduler("Climbing wall bookings").DragAsync("Youth team", new DateTime(2026, 6, 17, 17, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Youth team to Wed Jun 17, 5:00 PM to 6:30 PM");
        await Expect(Cell(page, "2026-06-17", 34).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldMoveAnAllDayEventByDays_WhenDraggedAlongTheAllDayRow(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        await ScrollNearTopAsync(Event(page, "Bouldering festival"));

        // The festival's bar spans two days, so the drag counts from its first.
        await page.Tb().Scheduler("Climbing wall bookings").DragAsync("Bouldering festival", new DateOnly(2026, 6, 16));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Bouldering festival to Tue Jun 16");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drop_ShouldPutTheSecondEventBackAndClearTheFirst_WhenDroppedBeforeTheFirstIsAnswered(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, "/scheduler-slow-move"));
        var (alpha, beta) = (Event(page, "Alpha"), Event(page, "Beta"));

        // Alpha's check takes a while and then refuses it.
        await alpha.FocusAsync();
        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        await beta.FocusAsync();
        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");

        await Expect(beta).Not.ToHaveAttributeAsync("data-moving", "");
        await Expect(Cell(page, "2026-06-15", 26).Locator("[data-text='Beta']")).ToHaveCountAsync(1);
        await Expect(alpha).Not.ToHaveAttributeAsync("data-moving", "", new() { Timeout = 10_000 });
        Assert.Equal("", await alpha.EvaluateAsync<string>("alpha => alpha.style.translate"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldThrow_WhenTheEventStartsBeforeTheDaysShown(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var scheduler = page.Tb().Scheduler("Climbing wall bookings");
        await scheduler.ShowViewAsync(SchedulerView.Day);
        await scheduler.GoToAsync(new DateOnly(2026, 6, 20));

        // The festival started the day before, so the day shows the rest of its bar.
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scheduler.MoveAsync("Bouldering festival", new DateOnly(2026, 6, 20)));

        Assert.StartsWith("\"Bouldering festival\" starts before the days shown", thrown.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldKeepTheTimeOfDay_WhenDraggedToAnotherDayInTheMonthView(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var scheduler = page.Tb().Scheduler("Climbing wall bookings");
        await scheduler.ShowViewAsync(SchedulerView.Month);

        await scheduler.DragAsync("Youth team", new DateOnly(2026, 6, 24));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Youth team to Wed Jun 24, 4:00 PM to 5:30 PM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveOnlyTheEnd_WhenTheBottomEdgeIsDragged(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        await ScrollNearTopAsync(Event(page, "Youth team"));
        var handle = (await Event(page, "Youth team").Locator("[data-part=resize]").BoundingBoxAsync())!;
        var slot = (await Cell(page, "2026-06-16", 32).BoundingBoxAsync())!.Height;

        await page.Mouse.MoveAsync(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(handle.X + handle.Width / 2, handle.Y + handle.Height / 2 + 2 * slot,
            new() { Steps = 8 });
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Resized Youth team to Tue Jun 16, 4:00 PM to 6:30 PM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldShowTheReasonAndMoveNothing_WhenCanMoveRefusesThePlace(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var youth = Event(page, "Youth team");
        await ScrollNearTopAsync(youth);
        var from = (await youth.BoundingBoxAsync())!;
        // 8:00 PM would end the booking at 9:30 PM, after the wall closes.
        var to = (await Cell(page, "2026-06-16", 40).BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, to.Y + 2, new() { Steps = 10 });
        await Expect(youth).ToHaveAttributeAsync("data-drop-refused", "");
        await Expect(page.Locator("[data-part=drop-reason]")).ToHaveTextAsync("The wall is open from 9:00 AM to 9:00 PM.");
        await Expect(page.Locator("[data-part=drop-reason]")).ToBeVisibleAsync();
        await page.Mouse.UpAsync();

        await Expect(page.Locator("[data-part=drop-reason]")).Not.ToBeVisibleAsync();
        await Expect(Cell(page, "2026-06-16", 32).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldScrollTheGrid_WhenTheEventIsHeldNearTheBottomOfTheGrid(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var youth = Event(page, "Youth team");
        await ScrollNearTopAsync(youth);
        var scroller = page.Locator("[data-part=scroll]");
        var box = (await scroller.BoundingBoxAsync())!;
        var from = (await youth.BoundingBoxAsync())!;
        var before = await scroller.EvaluateAsync<double>("scroller => scroller.scrollTop");

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, box.Y + box.Height - 4, new() { Steps = 10 });
        await page.WaitForFunctionAsync("before => document.querySelector('[data-part=scroll]').scrollTop > before + 40",
            before);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("");
        await Expect(page.Locator("[data-moving]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChangeTime_ShouldMoveTheEventToTheTimesTyped_WhenChosenFromItsMenu(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var key = (await Event(page, "Youth team").GetAttributeAsync("data-key"))!;

        await page.Tb().ContextMenu("Event actions").On(key).ChooseAsync("Change time…");
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Change the time of Youth team" });
        await Expect(dialog).ToBeVisibleAsync();
        await page.Tb().DateTimePicker("Start").ChooseAsync(new DateTime(2026, 6, 26, 9, 0, 0));
        await page.Tb().DateTimePicker("End").ChooseAsync(new DateTime(2026, 6, 26, 10, 30, 0));
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Youth team to Fri Jun 26, 9:00 AM to 10:30 AM");
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldOpenOnAnEventOnly_WhenRightClickedOrOnShiftF10(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var menu = page.GetByRole(AriaRole.Menu, new() { Name = "Event actions" });
        await Expect(page.Locator(".tb-context-menu[data-ready]")).ToHaveCountAsync(1);
        // Scrolled first, so focus doesn't scroll the event into view, which would close the menu.
        await ScrollNearTopAsync(Event(page, "Youth team"));
        await Event(page, "Youth team").FocusAsync();

        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Change time…" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(menu).ToBeHiddenAsync();

        // An empty slot leaves the right-click to the browser, whose own menu opens.
        var prevented = page.EvaluateAsync<bool>("() => new Promise(resolve => document.addEventListener("
            + "'contextmenu', event => resolve(event.defaultPrevented), { once: true }))");
        await Cell(page, "2026-06-17", 30).ClickAsync(new() { Button = MouseButton.Right });
        Assert.False(await prevented);
        await Expect(menu).ToBeHiddenAsync();
    }
}
