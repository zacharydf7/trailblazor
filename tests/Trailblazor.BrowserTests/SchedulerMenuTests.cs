using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// An event's menu with the app's own items, in a scheduler inside another context menu's area.
public class SchedulerMenuTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Choir(IPage page) => page.Locator("[data-part=event][data-text=Choir]");

    private static ILocator Slot(IPage page, int slot) => page.Locator($"[role=gridcell][data-slot='{slot}']");

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/scheduler-menu", options);
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Expect(page.Locator(".tb-context-menu[data-ready]")).ToHaveCountAsync(2);
        return page;
    }

    // One menu is open, the one that holds this item, and Escape closes it.
    private static async Task OnlyAsync(IPage page, string item)
    {
        await Expect(Item(page, item)).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldBeTheEventsOrTheOneAroundTheScheduler_WhenOpenedOnAnEventOrAnEmptySlot(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await Choir(page).ClickAsync(new() { Button = MouseButton.Right });
        await Expect(Item(page, "Delete Choir")).ToBeFocusedAsync();
        // A right-click on the event's own menu opens no other menu.
        await Item(page, "Delete Choir").ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Delete Choir");
        await Slot(page, 22).ClickAsync(new() { Button = MouseButton.Right });
        await OnlyAsync(page, "Print");
        await Slot(page, 22).FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await OnlyAsync(page, "Print");
        await Choir(page).FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Delete Choir").PressAsync("Enter");

        // The event is gone, so its slot takes focus.
        await Expect(Choir(page)).ToHaveCountAsync(0);
        await Expect(Slot(page, 18)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldGiveFocusToTheAgenda_WhenItsOnlyEventIsDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/scheduler-menu?agenda=true");
        await Expect(page.Locator(".tb-context-menu[data-ready]")).ToHaveCountAsync(2);
        await Choir(page).FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Delete Choir").PressAsync("Enter");

        await Expect(page.Locator("[data-part=empty]")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=agenda]")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task ContextMenu_ShouldOpenTheMenuAroundTheScheduler_WhenTheHelperIsGivenAnEmptySlot()
    {
        var page = await OpenReadyAsync("chromium");

        Assert.Equal(["Print"], await page.Tb().ContextMenu().On(Slot(page, 22)).ItemsAsync());
        Assert.Equal(["Delete Choir"], await page.Tb().ContextMenu().On(Choir(page)).ItemsAsync());
    }

    // Only Chromium can drive touch from Playwright.
    [Theory]
    [InlineData("Delete Choir")]
    [InlineData("Print")]
    public async Task LongPress_ShouldOpenTheEventsMenuOrTheOneAroundTheScheduler_WhenAFingerRestsOnAnEventOrASlot(
        string item)
    {
        var page = await OpenReadyAsync("chromium", new() { HasTouch = true });
        var touch = await page.Context.NewCDPSessionAsync(page);
        var box = (await (item == "Print" ? Slot(page, 22) : Choir(page)).BoundingBoxAsync())!;

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", box.X + box.Width / 2, box.Y + 5);
        await Expect(Item(page, item)).ToBeVisibleAsync();
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(1);
    }
}
