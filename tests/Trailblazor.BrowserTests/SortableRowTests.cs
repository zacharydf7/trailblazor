using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SortableRowTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMarkTheItemsStartEdgeAndMoveBeforeIt_WhenDroppedOnItsLeftHalfInARow(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var lake = (await Item(page, "Lake").BoundingBoxAsync())!;

        await DragAsync(page, "Falls", lake.X + lake.Width * 0.25f, lake.Y + lake.Height / 2, async () =>
        {
            await Expect(Item(page, "Lake")).ToHaveAttributeAsync("data-drop", "before");
            var shadow = await ShadowAsync(Item(page, "Lake"));
            Assert.Equal([2, 0], shadow);
        });

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Falls, Lake, Ridge");
        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("Falls moved to position 2 of 4.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMarkTheItemsRightEdgeAndMoveBeforeIt_WhenDroppedOnItsRightHalfInARightToLeftRow(
        string browser)
    {
        var page = await OpenReadyAsync(browser, rightToLeft: true);
        var lake = (await Item(page, "Lake").BoundingBoxAsync())!;

        await DragAsync(page, "Falls", lake.X + lake.Width * 0.75f, lake.Y + lake.Height / 2, async () =>
        {
            await Expect(Item(page, "Lake")).ToHaveAttributeAsync("data-drop", "before");
            var shadow = await ShadowAsync(Item(page, "Lake"));
            Assert.Equal([-2, 0], shadow);
        });

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Falls, Lake, Ridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMarkTheItemsStartEdgeWithABorder_WhenColorsAreForcedInARow(string browser)
    {
        var page = await OpenReadyAsync(browser, options: new() { ForcedColors = ForcedColors.Active });
        var lake = (await Item(page, "Lake").BoundingBoxAsync())!;
        var pine = (await Item(page, "Pine").BoundingBoxAsync())!;

        await DragAsync(page, "Falls", lake.X + lake.Width * 0.25f, lake.Y + lake.Height / 2, async () =>
        {
            await Expect(Item(page, "Lake")).ToHaveCSSAsync("border-left-width", "2px");
            await Expect(Item(page, "Lake")).ToHaveCSSAsync("border-left-style", "solid");
            await Expect(Item(page, "Lake")).ToHaveCSSAsync("border-top-width", "1px");
        });
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Falls, Lake, Ridge");

        await DragAsync(page, "Ridge", pine.X + pine.Width * 0.25f, pine.Y + pine.Height / 2, async () =>
        {
            await Expect(Item(page, "Pine")).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(Item(page, "Pine")).ToHaveCSSAsync("border-left-style", "dashed");
        });
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Falls, Lake, Ridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldPointToTheNearestItem_WhenDroppedInTheGapBetweenTwoItemsOfARow(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var lake = (await Item(page, "Lake").BoundingBoxAsync())!;
        var ridge = (await Item(page, "Ridge").BoundingBoxAsync())!;
        // The list itself, between the two items, is under the pointer here.
        var gap = (lake.X + lake.Width + ridge.X) / 2;

        await DragAsync(page, "Pine", gap, lake.Y + lake.Height / 2, async () =>
            await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(1));

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Lake, Pine, Ridge, Falls");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldPointToTheNearestItemOnAnyLine_WhenDraggedOverAWrappingList(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var north = (await Item(page, "North").BoundingBoxAsync())!;
        Assert.True((await Item(page, "Summit").BoundingBoxAsync())!.Y > north.Y + north.Height);

        await DragAsync(page, "Summit", north.X + north.Width * 0.25f, north.Y + north.Height / 2, async () =>
            await Expect(Item(page, "North")).ToHaveAttributeAsync("data-drop", "before"));
        await Expect(page.GetByTestId("cards")).ToHaveTextAsync("Summit, North, East, South, West");
        // Just past the last card of the shorter second line, over no item.
        var west = (await Item(page, "West").BoundingBoxAsync())!;
        await DragAsync(page, "North", west.X + west.Width + 16, west.Y + west.Height / 2, async () =>
            await Expect(Item(page, "West")).ToHaveAttributeAsync("data-drop", "after"));

        await Expect(page.GetByTestId("cards")).ToHaveTextAsync("Summit, East, South, West, North");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldPointToTheNearestItemOfTheOtherRow_WhenDroppedInAGapOfAnotherListOfItsGroup(
        string browser)
    {
        var page = await OpenReadyAsync(browser, rightToLeft: true);

        await page.Tb().Sortable("Top shelf").DragToListAsync("Guides", "Bottom shelf", before: "Logs");
        await Expect(page.GetByTestId("bottom")).ToHaveTextAsync("Guides, Logs");
        var guides = (await Item(page, "Guides").BoundingBoxAsync())!;
        var logs = (await Item(page, "Logs").BoundingBoxAsync())!;
        // In right-to-left text Logs sits left of Guides, and the list itself is under the pointer between them.
        var gap = (logs.X + logs.Width + guides.X) / 2;
        await DragAsync(page, "Maps", gap, logs.Y + logs.Height / 2, async () =>
            await Expect(page.Locator("[aria-label='Bottom shelf'] [data-drop]")).ToHaveCountAsync(1));

        await Expect(page.GetByTestId("bottom")).ToHaveTextAsync("Guides, Maps, Logs");
        await Expect(page.GetByTestId("top")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldDropInTheTargetsColumn_WhenTheListWrapsIntoColumns(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var trailhead = (await Item(page, "Trailhead").BoundingBoxAsync())!;
        Assert.True((await Item(page, "Saddle").BoundingBoxAsync())!.X > trailhead.X + trailhead.Width);

        await page.Tb().Sortable("Signs").DragBeforeAsync("Trailhead", "Saddle");

        await Expect(page.GetByTestId("signs")).ToHaveTextAsync("Ford, Camp, Trailhead, Saddle");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemInReadingOrderAndKeepFocus_WhenLeftOrRightIsPressedInARow(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(page, "Lake");

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Ridge, Lake, Falls");
        await Expect(Handle(page, "Lake")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Lake, Ridge, Falls");
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Lake, Pine, Ridge, Falls");
        await Expect(Handle(page, "Lake")).ToBeFocusedAsync();
        await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(0);
        // A row without a group has no list above, so Up opens the handle's menu as a menu button's does.
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(1);
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Lake, Pine, Ridge, Falls");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemTheOtherWay_WhenLeftOrRightIsPressedInARightToLeftRow(string browser)
    {
        var page = await OpenReadyAsync(browser, rightToLeft: true);
        await FocusReadyAsync(page, "Lake");

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Ridge, Lake, Falls");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Pine, Lake, Ridge, Falls");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemToTheListAboveOrBelow_WhenUpOrDownIsPressedInARowOfAGroup(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(page, "Guides");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.GetByTestId("bottom")).ToHaveTextAsync("Logs, Guides");
        await Expect(Handle(page, "Guides")).ToBeFocusedAsync();
        // The last list of the group takes Down no further, and its menu stays closed.
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(page.GetByTestId("bottom")).ToHaveTextAsync("Guides, Logs");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(page.GetByTestId("top")).ToHaveTextAsync("Guides, Maps");
        // Nor does the first list take Up any further.
        await page.Keyboard.PressAsync("ArrowUp");

        await Expect(page.GetByTestId("top")).ToHaveTextAsync("Guides, Maps");
        await Expect(page.GetByTestId("bottom")).ToHaveTextAsync("Logs");
        await Expect(Handle(page, "Guides")).ToBeFocusedAsync();
        await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldKeepUpAndDownUnswapped_WhenARowOfAGroupIsRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser, rightToLeft: true);
        await FocusReadyAsync(page, "Guides");

        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(page.GetByTestId("bottom")).ToHaveTextAsync("Logs, Guides");
        await Expect(page.GetByTestId("top")).ToHaveTextAsync("Maps");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldDragAndMoveInReadingOrder_WhenTheListIsARow(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var photos = page.Tb().Sortable("Photos");

        await photos.DragAfterAsync("Pine", "Ridge");
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Lake, Ridge, Pine, Falls");
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await photos.DragBeforeAsync("Falls", "Lake");
        await Expect(page.GetByTestId("photos")).ToHaveTextAsync("Falls, Lake, Ridge, Pine");
        await photos.MoveAsync("Pine", 1);

        Assert.Equal(["Falls", "Pine", "Lake", "Ridge"], await photos.ItemsAsync());
        await page.Tb().Sortable("Cards").DragBeforeAsync("Summit", "North");
        await Expect(page.GetByTestId("cards")).ToHaveTextAsync("Summit, North, East, South, West");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RefusedDrop_ShouldShowItsReasonUnderTheItemInTheTopLayer_WhenTheRowsBoxClipsWhatOverflows(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var photos = page.Locator(".tb-sortable",
            new() { Has = page.GetByRole(AriaRole.List, new() { Name = "Photos" }) });
        await photos.EvaluateAsync("root => root.style.overflow = 'auto'");
        var pine = (await Item(page, "Pine").BoundingBoxAsync())!;

        await DragAsync(page, "Ridge", pine.X + pine.Width * 0.25f, pine.Y + pine.Height / 2, async () =>
        {
            var reason = photos.Locator("[data-part=drop-reason]");
            await Expect(reason).ToHaveTextAsync("The cover photo stays first.");
            Assert.True(await reason.EvaluateAsync<bool>("box => box.matches(':popover-open')"));
            var shown = (await reason.BoundingBoxAsync())!;
            var box = (await photos.BoundingBoxAsync())!;
            Assert.InRange(shown.Y, pine.Y + pine.Height - 1, pine.Y + pine.Height + 1);
            Assert.True(shown.Y + shown.Height > box.Y + box.Height, "The reason should reach past the box it's in.");
        });
        await Expect(photos.Locator("[data-part=drop-reason]")).ToBeHiddenAsync();
    }

    // Presses the item's handle, moves to the point, checks what shows, and lets go.
    private static async Task DragAsync(IPage page, string item, double x, double y, Func<Task> whileOver)
    {
        var from = (await Handle(page, item).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync((float)x, (float)y, new() { Steps = 10 });
        await whileOver();
        await page.Mouse.UpAsync();
    }

    // The drop line's offsets across and down, from the item's inset shadow.
    private static Task<double[]> ShadowAsync(ILocator item) => item.EvaluateAsync<double[]>(
        "item => getComputedStyle(item).boxShadow.match(/-?[\\d.]+px/g).slice(0, 2).map(parseFloat)");

    // The handle's menu starts its script on first focus and draws its trigger again, so keys wait for it.
    private static async Task FocusReadyAsync(IPage page, string item)
    {
        await Handle(page, item).FocusAsync();
        await Expect(Handle(page, item)).ToHaveAttributeAsync("data-ready", "");
    }

    private async Task<IPage> OpenReadyAsync(string browser, bool rightToLeft = false,
        BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/sortable-row", options);
        await Expect(page.Locator(".tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        if (rightToLeft)
        {
            await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        }

        return page;
    }

    private static ILocator Item(IPage page, string text) =>
        page.Locator("[data-part=item]").Filter(new() { HasText = text });

    private static ILocator Handle(IPage page, string text) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Move {text}", Exact = true });
}
