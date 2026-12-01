using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class MoveGroupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMoveTheItemIntoTheGridBeforeTheRowDroppedOn_WhenDraggedFromTheList(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await DragAsync(page, Handle(page, "Check weather"), Row(page, "Assigned", "Buy maps"), 0.25f, async () =>
            await Expect(Row(page, "Assigned", "Buy maps")).ToHaveAttributeAsync("data-drop", "before"));

        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Book campsite", "Check weather", "Buy maps"]);
        await Expect(Items(page)).ToHaveTextAsync(["Pack food", "Fill water"]);
        await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
        await Expect(Said(page)).ToHaveTextAsync("Check weather moved to Assigned, position 2 of 3.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMoveTheRowIntoAnEmptyGrid_WhenDraggedOntoIt(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var done = page.Locator("table[aria-label=Done] > tbody");

        await DragAsync(page, Handle(page, "Buy maps", "Assigned"), done, 0.5f, async () =>
            await Expect(done).ToHaveAttributeAsync("data-drop", "end"));

        await Expect(Rows(page, "Done")).ToHaveTextAsync(["Buy maps"]);
        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Book campsite"]);
        await Expect(Said(page)).ToHaveTextAsync("Buy maps moved to Done, position 1 of 1.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldLineTheEmptyRowAndMoveTheItemIn_WhenDraggedOntoAnEmptyVirtualizedGrid(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var later = page.Locator("table[aria-label=Later] > tbody");
        var handle = page.GetByRole(AriaRole.List, new() { Name = "Spare", Exact = true })
            .GetByRole(AriaRole.Button, new() { Name = "Move Sharpen saws", Exact = true });

        await DragAsync(page, handle, later.Locator(":scope > tr[data-part=empty]"), 0.5f, async () =>
        {
            await Expect(later).ToHaveAttributeAsync("data-drop", "end");
            await Expect(later.Locator(":scope > tr[data-part=empty] > td"))
                .Not.ToHaveCSSAsync("box-shadow", "none");
        });

        await Expect(Rows(page, "Later")).ToHaveTextAsync(["Sharpen saws"]);
        await Expect(Said(page)).ToHaveTextAsync("Sharpen saws moved to Later, position 1 of 1.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldShowWhyAndLeaveBoth_WhenTheGridItGoesToRefuses(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var reason = page.Locator("[data-part=grid]", new() { Has = page.Locator("table[aria-label=Assigned]") })
            .Locator("[data-part=drop-reason]");

        await DragAsync(page, Handle(page, "Fill water"), Row(page, "Assigned", "Book campsite"), 0.75f, async () =>
        {
            await Expect(Row(page, "Assigned", "Book campsite")).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(reason).ToHaveTextAsync("Fill water needs a lead first.");
            await Expect(reason).ToBeVisibleAsync();
        });

        await Expect(Said(page)).ToHaveTextAsync("Fill water needs a lead first.");
        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Book campsite", "Buy maps"]);
        await Expect(Items(page)).ToHaveTextAsync(["Pack food", "Check weather", "Fill water"]);
        await Expect(reason).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldMoveTheRowToTheChosenListAndKeepFocusOnItsHandle_WhenChosenWithTheKeys(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Book campsite", "Assigned"));

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[role=menu]:popover-open [role=menuitem]:focus")).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("End");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Done", Exact = true }))
            .ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Rows(page, "Done")).ToHaveTextAsync(["Book campsite"]);
        await Expect(Handle(page, "Book campsite", "Done")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Book campsite moved to Done, position 1 of 1.");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Unassigned", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Items(page)).ToHaveTextAsync(["Pack food", "Check weather", "Fill water", "Book campsite"]);
        await Expect(Handle(page, "Book campsite")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Book campsite moved to Unassigned, position 4 of 4.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheItemIntoTheGridBesideAndKeepFocusOnItsHandle_WhenRightIsPressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Check weather"));

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Book campsite", "Check weather", "Buy maps"]);
        await Expect(Handle(page, "Check weather", "Assigned")).ToBeFocusedAsync();
        await Expect(page.Locator("[role=menu]:popover-open")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldKeepTheRowInItsGrid_WhenLeftOrRightIsPressedOnItsHandle(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Book campsite", "Assigned"));

        // Down and Up follow each, so a move to another list would have reached the app first.
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Buy maps", "Book campsite"]);
        await Expect(Handle(page, "Book campsite", "Assigned")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowUp");

        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Book campsite", "Buy maps"]);
        await Expect(Rows(page, "Done")).ToHaveCountAsync(0);
        await Expect(Items(page)).ToHaveTextAsync(["Pack food", "Check weather", "Fill water"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldMoveBetweenTheListAndTheGrids_WhenGivenTheirLabels(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Grid("Assigned").MoveRowToListAsync("Buy maps", "Unassigned");
        await page.Tb().Grid("Assigned").DragRowToListAsync("Book campsite", "Done");
        await page.Tb().Sortable("Unassigned").DragToListAsync("Pack food", "Assigned");
        await page.Tb().Grid("Done").DragRowToListAsync("Book campsite", "Unassigned", before: "Check weather");

        await Expect(Items(page)).ToHaveTextAsync(["Book campsite", "Check weather", "Fill water", "Buy maps"]);
        await Expect(Rows(page, "Assigned")).ToHaveTextAsync(["Pack food"]);
        await Expect(Rows(page, "Done")).ToHaveCountAsync(0);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Grid("Assigned").MoveRowToListAsync("Pack food", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Grid("Assigned").DragRowToListAsync("Pack food", "Assigned"));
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
        var page = await OpenAsync(browser, "/move-group");
        await Expect(page.Locator(".tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=grid]:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    private static ILocator Items(IPage page) =>
        page.GetByRole(AriaRole.List, new() { Name = "Unassigned", Exact = true }).Locator(".tb-sortable__content");

    private static ILocator Rows(IPage page, string grid) =>
        page.Locator($"table[aria-label={grid}] > tbody > tr[data-part=row] > td[data-column]");

    private static ILocator Row(IPage page, string grid, string row) =>
        page.Locator($"table[aria-label={grid}] > tbody > tr[data-part=row]").Filter(new() { HasText = row });

    private static ILocator Said(IPage page) => page.Locator("[data-part=announcer] [role=status] p").Last;

    // A handle in the sortable list, or in a grid's row.
    private static ILocator Handle(IPage page, string item, string? grid = null) =>
        (grid is null ? page.GetByRole(AriaRole.List, new() { Name = "Unassigned", Exact = true })
            : page.Locator($"table[aria-label={grid}]"))
        .GetByRole(AriaRole.Button, new() { Name = $"Move {item}", Exact = true });
}
