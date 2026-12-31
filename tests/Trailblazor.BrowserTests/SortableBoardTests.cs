using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SortableBoardTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMoveTheItemIntoAnotherListBeforeTheItemDroppedOn_WhenDraggedThere(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await DragAsync(page, "Pack food", Item(page, "Book campsite"), 0.25f, async () =>
            await Expect(Item(page, "Book campsite")).ToHaveAttributeAsync("data-drop", "before"));

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Pack food, Book campsite");
        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Check weather, Fill water");
        await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=announcer] [role=status] p").Last)
            .ToHaveTextAsync("Pack food moved to Done, position 1 of 2.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMoveTheItemIntoAnEmptyList_WhenDraggedOntoIt(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await DragAsync(page, "Check weather", List(page, "Doing"), 0.5f, async () =>
            await Expect(List(page, "Doing")).ToHaveAttributeAsync("data-drop", "end"));

        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Check weather");
        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Pack food, Fill water");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMoveTheItemIntoTheGap_WhenDroppedBetweenTwoItemsOfAnotherList(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var above = (await Item(page, "Pack food").BoundingBoxAsync())!;
        var below = (await Item(page, "Check weather").BoundingBoxAsync())!;
        // The list itself, between the two items, is under the pointer here.
        var gap = (above.Y + above.Height + below.Y) / 2;
        var from = (await Handle(page, "Book campsite").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync(below.X + below.Width / 2, gap, new() { Steps = 10 });
        await Expect(Item(page, "Check weather")).ToHaveAttributeAsync("data-drop", "before");
        await page.Mouse.UpAsync();

        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Pack food, Book campsite, Check weather, Fill water");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldShowWhyAndLeaveBothLists_WhenTheListItGoesToRefuses(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await DragAsync(page, "Fill water", Item(page, "Book campsite"), 0.75f, async () =>
        {
            await Expect(Item(page, "Book campsite")).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(Root(page, "Done").Locator("[data-part=drop-reason]")).ToHaveTextAsync("Fill the water first.");
        });

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Book campsite");
        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Pack food, Check weather, Fill water");
        await Expect(Root(page, "Done").Locator("[data-part=drop-reason]")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemToTheListBesideAndKeepFocusOnItsHandle_WhenLeftOrRightIsPressed(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(page, "Check weather");

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Check weather");
        await Expect(Handle(page, "Check weather")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Check weather, Book campsite");
        await Expect(Handle(page, "Check weather")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Check weather");
        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Book campsite");
        await Expect(Handle(page, "Check weather")).ToBeFocusedAsync();
        await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemTheOtherWay_WhenThePageIsRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await FocusReadyAsync(page, "Pack food");

        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
    }

    // In WebAssembly a render finishes before the move does, so it must not ask for focus itself.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Focus_ShouldStayOnTheItemTheUserWentTo_WhenAnotherOneLandsBesideIt(string browser)
    {
        var page = await OpenAsync(browser, "/sortable-board?saving=true&mode=webassembly");
        await FocusReadyAsync(page, "Check weather");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Check weather");
        await Expect(Said(page, "Check weather")).ToHaveCountAsync(1);
        await FocusReadyAsync(page, "Pack food");

        await page.Keyboard.PressAsync("ArrowRight");
        await Handle(page, "Check weather").FocusAsync();
        await Expect(Said(page, "Pack food")).ToHaveCountAsync(1);

        await Expect(Handle(page, "Check weather")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Book campsite, Check weather");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldMoveThroughTheMenuAndDrag_WhenGivenTheListsLabel(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Sortable("To do").MoveToListAsync("Pack food", "Done");
        await page.Tb().Sortable("To do").DragToListAsync("Check weather", "Doing");
        await page.Tb().Sortable("Done").DragToListAsync("Pack food", "To do", before: "Fill water");

        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Pack food, Fill water");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Check weather");
        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Book campsite");
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Sortable("To do").MoveToListAsync("Fill water", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Sortable("To do").DragToListAsync("Fill water", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Sortable("To do").DragToListAsync("Fill water", "To do"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Sortable("To do").DragToListAsync("Fill water", "Done", before: "Nothing"));
    }

    // Presses the item's handle, moves onto the target at this height, checks what shows, and lets go.
    private static async Task DragAsync(IPage page, string item, ILocator target, float at, Func<Task> whileOver)
    {
        var from = (await Handle(page, item).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        var to = (await target.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height * at, new() { Steps = 10 });
        await whileOver();
        await page.Mouse.UpAsync();
    }

    // The handle's menu starts its script on first focus and draws its trigger again, so keys wait for it.
    internal static async Task FocusReadyAsync(IPage page, string item)
    {
        await Handle(page, item).FocusAsync();
        await Expect(Handle(page, item)).ToHaveAttributeAsync("data-ready", "");
    }

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/sortable-board");
        await Expect(page.Locator(".tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    // What is read out once a move is made and saved.
    private static ILocator Said(IPage page, string item) =>
        page.Locator("[data-part=announcer] [role=status] p", new() { HasText = $"{item} moved to" });

    private static ILocator List(IPage page, string name) =>
        page.GetByRole(AriaRole.List, new() { Name = name, Exact = true });

    private static ILocator Root(IPage page, string name) =>
        page.Locator(".tb-sortable", new() { Has = List(page, name) });

    private static ILocator Item(IPage page, string text) =>
        page.Locator("[data-part=item]").Filter(new() { HasText = text });

    internal static ILocator Handle(IPage page, string text) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Move {text}", Exact = true });
}

// A move to another list draws the item anew there, so a key pressed before the page hears of it would go to the item's
// old handle, or to nothing once that's gone.
public class SlowLinkSortableBoardTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool NeedsTheServer => true;

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(TimeSpan.FromMilliseconds(400));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldAllMoveTheItem_WhenPressedInARowBeforeTheFirstMoveShows(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Check weather");

        await PressAsync(page, "ArrowRight", "ArrowRight", "ArrowDown");

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Book campsite, Check weather");
        await Expect(SortableBoardTests.Handle(page, "Check weather")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldEachMoveTheItem_WhenPressedAsSoonAsTheLastMoveShows(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Pack food");

        await PressAsync(page, "ArrowDown");
        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Check weather, Pack food, Fill water");
        await PressAsync(page, "ArrowRight");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
        await PressAsync(page, "ArrowRight");
        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Pack food, Book campsite");
        await PressAsync(page, "ArrowLeft");

        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
        await Expect(SortableBoardTests.Handle(page, "Pack food")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldEachMoveTheItem_WhenTheAppIsStillSavingTheMoveToAnotherList(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board?saving=true", "Book campsite");

        await PressAsync(page, "ArrowLeft", "ArrowLeft", "ArrowDown", "ArrowDown");

        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Pack food, Check weather, Book campsite, Fill water");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemTheyWerePressedOn_WhenAnotherItemIsStillMoving(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Pack food");

        await PressAsync(page, "ArrowRight");
        await SortableBoardTests.Handle(page, "Check weather").FocusAsync();
        await PressAsync(page, "ArrowRight", "ArrowRight");

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Check weather, Book campsite");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemTheyWerePressedOn_WhenTheOneBeforeHasJustLanded(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Pack food");

        await PressAsync(page, "ArrowRight");
        await SortableBoardTests.Handle(page, "Check weather").FocusAsync();
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
        await PressAsync(page, "ArrowRight", "ArrowRight");

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Check weather, Book campsite");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
        await Expect(SortableBoardTests.Handle(page, "Check weather")).ToBeFocusedAsync();
    }

    // Each list makes its own move, so both items leave at once, and the first one's answer comes with focus on nothing.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemTheyWerePressedOn_WhenTwoItemsLandTogether(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board?saving=true", "Pack food");

        await PressAsync(page, "ArrowRight");
        await SortableBoardTests.Handle(page, "Book campsite").FocusAsync();
        await PressAsync(page, "ArrowLeft", "ArrowLeft");

        await Expect(page.GetByTestId("todo")).ToContainTextAsync("Book campsite");
        await Expect(page.GetByTestId("doing")).ToHaveTextAsync("Pack food");
        await Expect(SortableBoardTests.Handle(page, "Book campsite")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemTheyWerePressedOn_WhenTheOneBeforeHasJustMovedInTheList(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Pack food");

        await PressAsync(page, "ArrowDown");
        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Check weather, Pack food, Fill water");
        await SortableBoardTests.Handle(page, "Check weather").FocusAsync();
        await PressAsync(page, "ArrowRight", "ArrowRight");

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Check weather, Book campsite");
        await Expect(SortableBoardTests.Handle(page, "Check weather")).ToBeFocusedAsync();
    }

    // A menu gives focus back to its handle, and to a neighbor if the handle goes soon after.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldAllMoveTheItem_WhenItsMenuHasJustClosed(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Pack food");
        await PressAsync(page, "Enter");
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeVisibleAsync();
        await PressAsync(page, "Escape");
        await Expect(page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
        await Expect(SortableBoardTests.Handle(page, "Pack food")).ToBeFocusedAsync();

        await PressAsync(page, "ArrowRight", "ArrowRight");

        await Expect(page.GetByTestId("done")).ToHaveTextAsync("Pack food, Book campsite");
        await Expect(SortableBoardTests.Handle(page, "Pack food")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGoOnToTheNextMove_WhenAListRefusesTheItemInBetween(string browser)
    {
        var page = await OpenReadyAsync(browser, "/sortable-board", "Fill water");

        // To Doing, on to Done, which refuses it, and back, where it lands first.
        await PressAsync(page, "ArrowRight", "ArrowRight", "ArrowLeft");

        await Expect(page.Locator("[data-part=announcer] [role=status] p",
            new() { HasText = "Fill the water first." })).ToHaveCountAsync(1);
        await Expect(page.GetByTestId("todo")).ToHaveTextAsync("Fill water, Pack food, Check weather");
    }

    private static async Task PressAsync(IPage page, params string[] keys)
    {
        foreach (var key in keys)
        {
            await page.Keyboard.PressAsync(key);
        }
    }

    private async Task<IPage> OpenReadyAsync(string browser, string path, string item)
    {
        var page = await OpenAsync(browser, path);
        await Expect(page.Locator(".tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        await SortableBoardTests.FocusReadyAsync(page, item);
        return page;
    }
}
