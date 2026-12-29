namespace Trailblazor.BrowserTests;

public class TreeContextMenuTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Row(IPage page, string tree, string text) =>
        page.GetByRole(AriaRole.Tree, new() { Name = tree }).Locator($"[role=treeitem][data-text='{text}']");

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser, string path, string tree,
        BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, path, options);
        await Expect(page.GetByRole(AriaRole.Tree, new() { Name = tree })).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.Locator(".tb-context-menu:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    // The menu closes on a scroll, and the scroll that a click or the focus makes is reported a frame later.
    private static async Task ScrollToAsync(IPage page, ILocator row)
    {
        await row.ScrollIntoViewIfNeededAsync();
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
    }

    private static async Task RightClickAsync(IPage page, ILocator row)
    {
        await ScrollToAsync(page, row);
        await row.ClickAsync(new() { Button = MouseButton.Right });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldRenameTheNestedRowItOpenedOn_WhenRightClicked(string browser)
    {
        var page = await OpenReadyAsync(browser, "/examples/tree-view", "Trip folders");

        await RightClickAsync(page, Row(page, "Trip folders", "Ridge maps"));
        await Item(page, "Rename").ClickAsync();

        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Rename Ridge maps" })).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Summit maps");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByLabel("Last folder action")).ToHaveTextAsync("Renamed Ridge maps to Summit maps.");
        await Expect(Row(page, "Trip folders", "Summit maps")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldNameTheNewRowOrFocusTheNextOne_WhenOpenedWithShiftF10ToAddOrDelete(string browser)
    {
        var page = await OpenReadyAsync(browser, "/examples/tree-view", "Trip folders");
        await ScrollToAsync(page, Row(page, "Trip folders", "Ridge maps"));
        await Row(page, "Trip folders", "Ridge maps").FocusAsync();

        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(Item(page, "Rename")).ToBeFocusedAsync();
        await Item(page, "New folder inside").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Rename New folder 6" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(Row(page, "Trip folders", "New folder 6")).ToBeFocusedAsync();
        await Expect(Row(page, "Trip folders", "New folder 6")).ToHaveAttributeAsync("aria-level", "3");

        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Delete New folder 6").PressAsync("Enter");

        await Expect(page.GetByLabel("Last folder action")).ToHaveTextAsync("Deleted New folder 6.");
        await Expect(Row(page, "Trip folders", "New folder 6")).ToHaveCountAsync(0);
        await Expect(Row(page, "Trip folders", "Lake maps")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFindTheRowsItem_WhenTheTreeIsVirtualizedAndScrolled(string browser)
    {
        var page = await OpenReadyAsync(browser, "/tree-context-menu", "Numbers");
        await Row(page, "Numbers", "Number 1").FocusAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Row(page, "Numbers", "Number 2000")).ToBeFocusedAsync();

        await RightClickAsync(page, Row(page, "Numbers", "Number 1998"));
        await Item(page, "Choose 1998").ClickAsync();
        await Expect(page.GetByTestId("chosen")).ToHaveTextAsync("1998");
        await ScrollToAsync(page, Row(page, "Numbers", "Number 2000"));
        await Row(page, "Numbers", "Number 2000").FocusAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Choose 2000").PressAsync("Enter");

        await Expect(page.GetByTestId("chosen")).ToHaveTextAsync("2000");
    }

    // Only Chromium can drive touch from Playwright.
    [Fact]
    public async Task LongPress_ShouldOpenTheMovableRowsMenuAndMoveNothing_WhenTheFingerRestsAndLifts()
    {
        var (page, touch, _, _) = await PressAsync(page => Row(page, "Places", "Ridge"));

        await page.Clock.RunForAsync(2000);
        await Expect(Item(page, "Show Ridge")).ToBeVisibleAsync();
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.Clock.RunForAsync(500);

        await Expect(Item(page, "Show Ridge")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("moves")).ToHaveTextAsync("0");
        await Expect(Row(page, "Places", "Ridge")).Not.ToHaveAttributeAsync("data-dragging", "");
    }

    [Fact]
    public async Task LongPress_ShouldMoveTheRowAndOpenNoMenu_WhenTheFingerMovesOncePickedUp()
    {
        var (page, touch, x, y) = await PressAsync(page => Row(page, "Places", "Ridge"));
        var south = (await Row(page, "Places", "South").BoundingBoxAsync())!;

        await page.Clock.RunForAsync(300);
        await Expect(Row(page, "Places", "Ridge")).ToHaveAttributeAsync("data-dragging", "");
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", x, y + 20);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", x, south.Y + south.Height - 3);
        await page.Clock.RunForAsync(2000);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.Clock.RunForAsync(500);

        await Expect(page.GetByTestId("moves")).ToHaveTextAsync("1");
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task LongPress_ShouldOpenOnlyTheRowsMenu_WhenTheFingerRestsOnTheMoveHandle()
    {
        var (page, touch, _, _) = await PressAsync(page =>
            page.GetByRole(AriaRole.Button, new() { Name = "Move Ridge" }));

        await page.Clock.RunForAsync(2000);
        await Expect(Item(page, "Show Ridge")).ToBeVisibleAsync();
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.Clock.RunForAsync(500);

        await Expect(Item(page, "Show Ridge")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(1);
    }

    private async Task<(IPage Page, ICDPSession Touch, double X, double Y)> PressAsync(Func<IPage, ILocator> target)
    {
        var page = await OpenReadyAsync("chromium", "/tree-context-menu", "Places", new() { HasTouch = true });
        var box = (await target(page).BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
        var touch = await page.Context.NewCDPSessionAsync(page);
        await HoldTimersAsync(page);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        return (page, touch, x, y);
    }
}
