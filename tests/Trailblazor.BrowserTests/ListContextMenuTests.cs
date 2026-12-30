using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ListContextMenuTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Item(IPage page, string text) =>
        page.Locator("[data-part=item]").Filter(new() { HasText = text });

    private static ILocator Handle(IPage page, string item) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Move {item}", Exact = true });

    private static ILocator Choice(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser, string path, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, path, options);
        await Expect(page.Locator(".tb-sortable:not([data-ready]), .tb-context-menu:not([data-ready])"))
            .ToHaveCountAsync(0);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldActOnTheCard_WhenOpenedOnItsBodyOrItsHandle(string browser)
    {
        var page = await OpenReadyAsync(browser, "/examples/kanban/context-menu");
        var last = page.GetByLabel("Last permit action");
        var body = Item(page, "Ridge camp").Locator("[data-part=body]");

        await Item(page, "Lake canoes").ClickAsync(new() { Button = MouseButton.Right });
        await Choice(page, "Open").ClickAsync();
        await Expect(last).ToHaveTextAsync("Opened Lake canoes.");

        await body.FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Choice(page, "Open").PressAsync("Enter");
        await Expect(last).ToHaveTextAsync("Opened Ridge camp.");
        await Expect(body).ToBeFocusedAsync();

        await Handle(page, "Ridge camp").FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Choice(page, "Remove Ridge camp").PressAsync("Enter");
        await Expect(last).ToHaveTextAsync("Removed Ridge camp.");
        await Expect(Handle(page, "Lake canoes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusTheCardItself_WhenItLocksACardWithNothingToFocus(string browser)
    {
        var page = await OpenReadyAsync(browser, "/locked-cards");
        var card = Item(page, "Clear the path");

        await Handle(page, "Clear the path").FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Choice(page, "Lock").PressAsync("Enter");
        await Expect(Handle(page, "Clear the path")).ToHaveCountAsync(0);
        await Expect(card).ToBeFocusedAsync();
        Assert.False(await page.Tb().Kanban("Jobs").IsMovableAsync("Clear the path"));

        await page.Keyboard.PressAsync("Shift+F10");
        await Choice(page, "Unlock").PressAsync("Enter");
        await Expect(Handle(page, "Clear the path")).ToHaveCountAsync(1);
        await Expect(card).ToBeFocusedAsync();
        Assert.True(await page.Tb().Kanban("Jobs").IsMovableAsync("Clear the path"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusTheHandleThatTakesTheItemsPlace_WhenItRemovesTheItem(string browser)
    {
        var page = await OpenReadyAsync(browser, "/examples/sortable/context-menu");

        await Handle(page, "Lake camp").FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Choice(page, "Remove Lake camp").PressAsync("Enter");

        await Expect(page.GetByLabel("Last stop action")).ToHaveTextAsync("Removed Lake camp.");
        await Expect(Handle(page, "Pine shelter")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldActOnTheDrawnItem_WhenAVirtualListHasScrolled(string browser)
    {
        var page = await OpenReadyAsync(browser, "/examples/virtual-list/context-menu");
        var menu = page.Tb().ContextMenu("Sighting actions");

        var far = await page.Tb().VirtualList("Recent sightings").ItemAsync(999);
        await menu.On(far).ChooseAsync("Star");
        await Expect(far).ToContainTextAsync("Elk, starred");

        await far.FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Choice(page, "Remove sighting 1000").PressAsync("Enter");

        await Expect(page.GetByText("0 of 1999 starred")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Article, new() { Name = "Sighting 1001" })).ToBeFocusedAsync();
    }

    // Only Chromium can drive touch from Playwright.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LongPress_ShouldOpenOnlyTheItemsMenu_WhenTheFingerRestsOnItsHandleOrItsText(bool handle)
    {
        var page = await OpenReadyAsync("chromium", "/examples/sortable/context-menu", new() { HasTouch = true });
        var target = handle ? Handle(page, "Lake camp") : page.GetByText("Lake camp", new() { Exact = true });
        await target.ScrollIntoViewIfNeededAsync();
        var box = (await target.BoundingBoxAsync())!;
        var touch = await page.Context.NewCDPSessionAsync(page);
        await HoldTimersAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Clock.RunForAsync(2000);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.Clock.RunForAsync(500);

        await Expect(Choice(page, "Remove Lake camp")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Key_ShouldFocusTheCardItself_WhenItCannotMoveOnFromWhereItWent(string browser)
    {
        var page = await OpenReadyAsync(browser, "/locked-cards");

        await Handle(page, "Fix the bridge").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        // The card holds a list whose items have handles of their own.
        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Done" }).Locator(":scope > [data-part=item]")
            .Filter(new() { HasText = "Fix the bridge" })).ToBeFocusedAsync();
        await Expect(Handle(page, "Fix the bridge")).ToHaveCountAsync(0);
    }
}
