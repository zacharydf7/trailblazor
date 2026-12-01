using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The docs example: a backlog beside a board that shares its MoveGroup, whose CanMove refuses a job from the backlog
// straight into Done.
public class KanbanMoveGroupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveAnItemOntoTheBoardAndBackWithFocus_WhenRightAndLeftArePressedOnItsHandle(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Backlog", "Order gravel"));

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Items(page, "To do")).ToHaveTextAsync(["Clear fallen trees", "Order gravel"]);
        await Expect(Handle(page, "To do", "Order gravel")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Order gravel moved to To do, position 2 of 2.");
        await FocusReadyAsync(Handle(page, "To do", "Order gravel"));
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Items(page, "Backlog")).ToHaveTextAsync(["Survey the north loop", "Order gravel",
            "Repaint the trail map"]);
        await Expect(Items(page, "To do")).ToHaveTextAsync(["Clear fallen trees"]);
        await Expect(Handle(page, "Backlog", "Order gravel")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Order gravel moved to Backlog, position 2 of 3.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldMoveTheCardToTheBacklogAndKeepFocusOnIt_WhenChosenWithTheKeys(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Doing", "Fix the footbridge"));

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[role=menu]:popover-open [role=menuitem]:focus")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Backlog", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Items(page, "Backlog")).ToHaveTextAsync(["Survey the north loop", "Order gravel",
            "Repaint the trail map", "Fix the footbridge"]);
        await Expect(Items(page, "Doing")).ToHaveCountAsync(0);
        await Expect(Handle(page, "Backlog", "Fix the footbridge")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Fix the footbridge moved to Backlog, position 4 of 4.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldDropAnItemBeforeTheCardItIsOver_WhenDraggedFromTheBacklog(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var card = Item(page, "To do", "Clear fallen trees");

        await DragAsync(page, Handle(page, "Backlog", "Survey the north loop"), card, 0.25f, async () =>
            await Expect(card).ToHaveAttributeAsync("data-drop", "before"));

        await Expect(Items(page, "To do")).ToHaveTextAsync(["Survey the north loop", "Clear fallen trees"]);
        await Expect(Items(page, "Backlog")).ToHaveTextAsync(["Order gravel", "Repaint the trail map"]);
        await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
        await Expect(Said(page)).ToHaveTextAsync("Survey the north loop moved to To do, position 1 of 2.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldShowWhyInTheColumnAndLeaveBoth_WhenTheBoardRefusesTheDrop(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var done = List(page, "Done");
        var reason = page.Locator(".tb-sortable", new() { Has = done }).Locator("[data-part=drop-reason]");

        await DragAsync(page, Handle(page, "Backlog", "Order gravel"), done, 0.5f, async () =>
        {
            await Expect(done).ToHaveAttributeAsync("data-drop", "end");
            await Expect(done).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(reason).ToHaveTextAsync("Start a job before it's done.");
            await Expect(reason).ToBeVisibleAsync();
        });

        await Expect(Said(page)).ToHaveTextAsync("Start a job before it's done.");
        await Expect(Items(page, "Done")).ToHaveCountAsync(0);
        await Expect(Items(page, "Backlog")).ToHaveTextAsync(["Survey the north loop", "Order gravel",
            "Repaint the trail map"]);
        await Expect(reason).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldMoveCardsOffTheBoardAndItemsOntoIt_WhenGivenTheListsLabels(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var board = page.Tb().Kanban("Trail jobs");
        var backlog = page.Tb().Sortable("Backlog");

        await board.MoveCardToListAsync("Fix the footbridge", "Backlog");
        await board.DragCardToListAsync("Clear fallen trees", "Backlog", before: "Order gravel");
        await backlog.DragToListAsync("Survey the north loop", "Doing");
        await backlog.MoveToListAsync("Order gravel", "To do");

        Assert.Equal(["Order gravel"], await board.CardsAsync("To do"));
        Assert.Equal(["Survey the north loop"], await board.CardsAsync("Doing"));
        Assert.Equal(["Clear fallen trees", "Repaint the trail map", "Fix the footbridge"], await backlog.ItemsAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => board.MoveCardToListAsync("Order gravel", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => board.DragCardToListAsync("Survey the north loop", "Doing"));
    }

    // Presses the handle, moves onto the target at this height, checks what shows, and lets go.
    private static async Task DragAsync(IPage page, ILocator handle, ILocator target, float at, Func<Task> whileOver)
    {
        var from = (await handle.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        var to = (await target.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(to.X + to.Width / 2, to.Y + to.Height * at, new() { Steps = 10 });
        await whileOver();
        await page.Mouse.UpAsync();
    }

    // The handle's menu starts its script on first focus and draws its trigger again, so keys wait for it.
    private static async Task FocusReadyAsync(ILocator handle)
    {
        await handle.FocusAsync();
        await Expect(handle).ToHaveAttributeAsync("data-ready", "");
    }

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/move-group");
        await Expect(page.Locator(".tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    // The backlog or a column's list, each named by its label.
    private static ILocator List(IPage page, string list) =>
        page.GetByRole(AriaRole.List, new() { Name = list, Exact = true });

    private static ILocator Items(IPage page, string list) => List(page, list).Locator(".tb-sortable__content");

    private static ILocator Item(IPage page, string list, string item) =>
        List(page, list).Locator(":scope > [data-part=item]").Filter(new() { HasText = item });

    private static ILocator Handle(IPage page, string list, string item) =>
        List(page, list).GetByRole(AriaRole.Button, new() { Name = $"Move {item}", Exact = true });

    private static ILocator Said(IPage page) => page.Locator("[data-part=announcer] [role=status] p").Last;
}
