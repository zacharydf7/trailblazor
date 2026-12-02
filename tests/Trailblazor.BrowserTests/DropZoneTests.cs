using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DropZoneTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldRaiseOnMoveAndShowTheItemInTheZone_WhenDraggedOntoIt(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await DragAsync(page, Handle(page, "Lake path"), Zone(page, "Cover"), async () =>
            await Expect(Zone(page, "Cover")).ToHaveAttributeAsync("data-drop", "end"));

        await Expect(page.GetByTestId("cover")).ToHaveTextAsync("Lake path");
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Ridge at dawn, Old mill");
        Assert.Equal("Lake path", await page.Tb().DropZone("Cover").ItemAsync());
        await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
        await Expect(Said(page)).ToHaveTextAsync("Lake path moved to Cover.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldShowWhyAndLeaveBoth_WhenTheZoneRefusesTheItem(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var reason = Zone(page, "Cover").Locator("[data-part=drop-reason]");

        await DragAsync(page, Handle(page, "Old mill"), Zone(page, "Cover"), async () =>
        {
            await Expect(Zone(page, "Cover")).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(reason).ToBeVisibleAsync();
            await Expect(reason).ToHaveTextAsync("Pick a photo of a trail.");
        });

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Ridge at dawn, Lake path, Old mill");
        await Expect(page.GetByTestId("cover")).ToBeEmptyAsync();
        await Expect(reason).ToBeHiddenAsync();
        await Expect(Said(page)).ToHaveTextAsync("Pick a photo of a trail.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RefusedDrop_ShouldShowADashedOutlineAndABorderedReason_WhenColorsAreForced(string browser)
    {
        var page = await OpenReadyAsync(browser, new() { ForcedColors = ForcedColors.Active });
        var reason = Zone(page, "Cover").Locator("[data-part=drop-reason]");

        await DragAsync(page, Handle(page, "Old mill"), Zone(page, "Cover"), async () =>
        {
            await Expect(Zone(page, "Cover")).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(Zone(page, "Cover")).ToHaveCSSAsync("outline-style", "dashed");
            await Expect(reason).ToBeVisibleAsync();
            await Expect(reason).ToHaveCSSAsync("border-top-style", "solid");
            await Expect(reason).ToHaveCSSAsync("border-top-width", "1px");
        });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldMoveTheItemIntoTheZoneAndFocusItsHandle_WhenChosenWithTheKeys(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Ridge at dawn"));

        await ChooseWithKeysAsync(page, "Move to Cover");

        await Expect(page.GetByTestId("cover")).ToHaveTextAsync("Ridge at dawn");
        await Expect(Zone(page, "Cover").GetByRole(AriaRole.Button, new() { Name = "Move Ridge at dawn" }))
            .ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Ridge at dawn moved to Cover.");

        // The held item's handle offers the group's lists, and the item goes back with focus.
        await ChooseWithKeysAsync(page, "Move to Photos");

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Lake path, Old mill, Ridge at dawn");
        await Expect(page.GetByTestId("cover")).ToBeEmptyAsync();
        await Expect(Handle(page, "Ridge at dawn")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Ridge at dawn moved to Photos, position 3 of 3.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldFocusTheZone_WhenAnItemMovesIntoAZoneThatKeepsNothing(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Lake path"));

        await ChooseWithKeysAsync(page, "Move to Trash");

        await Expect(page.GetByTestId("trash")).ToHaveTextAsync("Lake path");
        await Expect(Zone(page, "Trash")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Lake path moved to Trash.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldPassOverTheZones_WhenRightIsPressedOnAListsHandle(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Lake path"));

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByTestId("archive")).ToHaveTextAsync("Lake path");
        await Expect(page.GetByTestId("cover")).ToBeEmptyAsync();
        await Expect(page.GetByTestId("trash")).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldDragAnItemIntoTheZoneAndBackOut_WhenGivenTheZonesLabel(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var cover = page.Tb().DropZone("Cover");

        await page.Tb().Sortable("Photos").DragToListAsync("Lake path", "Cover");
        Assert.Equal("Lake path", await cover.ItemAsync());

        await cover.DragToListAsync("Photos", before: "Ridge at dawn");
        Assert.Null(await cover.ItemAsync());
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Lake path, Ridge at dawn, Old mill");
    }

    // Opens the focused handle's menu with Enter, moves to the item with Down, and chooses it with Enter.
    private static async Task ChooseWithKeysAsync(IPage page, string move)
    {
        await page.Keyboard.PressAsync("Enter");
        var focused = page.Locator("[role=menu]:popover-open [role=menuitem]:focus");
        await Expect(focused).ToHaveCountAsync(1);
        for (var step = 0; step < 10 && (await focused.TextContentAsync())!.Trim() != move; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await Expect(focused).ToHaveTextAsync(move);
        await page.Keyboard.PressAsync("Enter");
    }

    private static async Task DragAsync(IPage page, ILocator handle, ILocator target, Func<Task> whileOver)
    {
        var from = (await handle.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        var to = (await target.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 10 });
        await whileOver();
        await page.Mouse.UpAsync();
    }

    // The handle's menu starts its script on first focus and draws its trigger again, so keys wait for it.
    private static async Task FocusReadyAsync(ILocator handle)
    {
        await handle.FocusAsync();
        await Expect(handle).ToHaveAttributeAsync("data-ready", "");
    }

    private async Task<IPage> OpenReadyAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/drop-zone", options);
        await Expect(page.Locator(":is(.tb-sortable, .tb-drop-zone):not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    private static ILocator Zone(IPage page, string label) =>
        page.GetByRole(AriaRole.Group, new() { Name = label, Exact = true });

    private static ILocator Handle(IPage page, string text) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Move {text}", Exact = true });

    private static ILocator Said(IPage page) => page.Locator("[data-part=announcer] [role=status] p").Last;
}
