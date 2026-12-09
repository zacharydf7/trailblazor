using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeMoveGroupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Menu_ShouldMoveTheRowToTheGridAndOnToTheEmptyTreeWithFocus_WhenChosenWithTheKeys(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(Handle(page, "Ridge"));

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[role=menu]:popover-open [role=menuitem]:focus")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Inbox", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Rows(page)).ToHaveTextAsync(["Creek", "Falls", "Ridge"]);
        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Pass", "South", "Lake"]);
        await Expect(GridHandle(page, "Ridge")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Ridge moved to Inbox, position 3 of 3.");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[role=menu]:popover-open [role=menuitem]:focus")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Archive", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Texts(page, "Archive")).ToHaveTextAsync(["Ridge"]);
        await Expect(Rows(page)).ToHaveTextAsync(["Creek", "Falls"]);
        await Expect(Row(page, "Archive", "Ridge")).ToBeFocusedAsync();
        await Expect(Said(page)).ToHaveTextAsync("Ridge moved to Archive, position 1 of 1.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldMoveIntoTheGridBeforeTheRowDroppedOn_WhenDraggedThere(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var falls = page.Locator("table[aria-label=Inbox] > tbody > tr[data-part=row]")
            .Filter(new() { HasText = "Falls" });

        await DragAsync(page, Row(page, "Trails", "Lake"), falls, 0.25f, async () =>
            await Expect(falls).ToHaveAttributeAsync("data-drop", "before"));

        await Expect(Rows(page)).ToHaveTextAsync(["Creek", "Lake", "Falls"]);
        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "Pass", "South"]);
        await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
        await Expect(Said(page)).ToHaveTextAsync("Lake moved to Inbox, position 2 of 3.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldMoveTheGridsRowIntoTheTreesRow_WhenDroppedOnItsMiddle(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var south = Row(page, "Trails", "South");

        await DragAsync(page, GridHandle(page, "Creek"), south, 0.5f, async () =>
            await Expect(south).ToHaveAttributeAsync("data-drop", "inside"));

        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "Pass", "South", "Lake", "Creek"]);
        await Expect(Rows(page)).ToHaveTextAsync(["Falls"]);
        await Expect(Said(page)).ToHaveTextAsync("Creek moved to Trails, into South.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldPutTheGridsRowAfterTheOpenRow_WhenDroppedOnItsLastRowUnderItsIndent(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var pass = Row(page, "Trails", "Pass");
        // Pass sits one indent in, so half its padding is in North's level.
        var x = await pass.EvaluateAsync<float>(
            "row => row.getBoundingClientRect().left + parseFloat(getComputedStyle(row).paddingInlineStart) / 2");

        await DragAsync(page, GridHandle(page, "Creek"), pass, 0.9f, async () =>
            await Expect(pass).ToHaveAttributeAsync("data-drop-level", "0"), x);

        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "Pass", "Creek", "South", "Lake"]);
        await Expect(Row(page, "Trails", "Creek")).ToHaveAttributeAsync("aria-level", "1");
        await Expect(Said(page)).ToHaveTextAsync("Creek moved to Trails, after North.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldOutlineTheEmptyTreeAndMoveIn_WhenDraggedOntoIt(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var archive = page.Locator(".tb-tree[aria-label=Archive]");

        await DragAsync(page, Row(page, "Trails", "Pass"), archive, 0.5f, async () =>
        {
            await Expect(archive).ToHaveAttributeAsync("data-drop", "end");
            await Expect(archive).Not.ToHaveCSSAsync("outline-style", "none");
        });

        await Expect(Texts(page, "Archive")).ToHaveTextAsync(["Pass"]);
        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "South", "Lake"]);
        await Expect(Said(page)).ToHaveTextAsync("Pass moved to Archive, position 1 of 1.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldShowWhyInTheTreeAndLeaveBoth_WhenTheTreeRefuses(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var north = Row(page, "Trails", "North");
        var reason = page.Locator(".tb-tree[aria-label=Trails] > [data-part=drop-reason]");
        var summit = page.GetByRole(AriaRole.List, new() { Name = "Wishlist", Exact = true })
            .GetByRole(AriaRole.Button, new() { Name = "Move Summit", Exact = true });

        await DragAsync(page, summit, north, 0.5f, async () =>
        {
            await Expect(north).ToHaveAttributeAsync("data-drop-refused", "");
            await Expect(reason).ToHaveTextAsync("North takes no new trails.");
            await Expect(reason).ToBeVisibleAsync();
        });

        await Expect(Said(page)).ToHaveTextAsync("North takes no new trails.");
        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "Pass", "South", "Lake"]);
        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Wishlist", Exact = true })
            .Locator(".tb-sortable__content")).ToHaveTextAsync(["Summit"]);
        await Expect(reason).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Handle_ShouldOutlineTheTreeAndPutTheItemAfterItsLastTopLevelRow_WhenDroppedPastTheRows(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var trails = page.Locator(".tb-tree[aria-label=Trails]");

        await DragAsync(page, WishlistHandle(page, "Summit"), trails, 0.95f, async () =>
        {
            await Expect(trails).ToHaveAttributeAsync("data-drop", "end");
            await Expect(trails).Not.ToHaveCSSAsync("outline-style", "none");
        });

        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "Pass", "South", "Lake", "Summit"]);
        await Expect(Row(page, "Trails", "Summit")).ToHaveAttributeAsync("aria-level", "1");
        await Expect(Said(page)).ToHaveTextAsync("Summit moved to Trails, after South.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldPassOverTheTreeToTheGrid_WhenLeftIsPressedOnTheListsHandle(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await FocusReadyAsync(WishlistHandle(page, "Summit"));

        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Rows(page)).ToHaveTextAsync(["Summit", "Creek", "Falls"]);
        await Expect(GridHandle(page, "Summit")).ToBeFocusedAsync();
        await Expect(page.Locator(".tb-tree[aria-label=Archive] [role=treeitem]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldMoveAloneToAnotherList_WhenDraggedWithOtherRowsSelected(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var falls = page.Locator("table[aria-label=Inbox] > tbody > tr[data-part=row]")
            .Filter(new() { HasText = "Falls" });
        await page.Tb().Tree("Trails").SelectAsync("North", "Ridge");
        await Row(page, "Trails", "Pass").ClickAsync(new() { Modifiers = [KeyboardModifier.Control] });
        await Expect(Row(page, "Trails", "Pass")).ToHaveAttributeAsync("aria-selected", "true");

        await DragAsync(page, Row(page, "Trails", "Ridge"), falls, 0.75f, async () =>
            await Expect(falls).ToHaveAttributeAsync("data-drop", "after"));

        await Expect(Rows(page)).ToHaveTextAsync(["Creek", "Falls", "Ridge"]);
        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Pass", "South", "Lake"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldMoveRowsBetweenTheTreesTheGridAndTheList_WhenGivenTheirLabels(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Tree("Trails").MoveToListAsync(["North", "Pass"], "Wishlist");
        await page.Tb().Tree("Trails").DragToListAsync(["South", "Lake"], "Archive");
        await page.Tb().Grid("Inbox").DragRowToListAsync("Creek", "Trails", before: "South");
        await page.Tb().Sortable("Wishlist").DragToListAsync("Summit", "Archive", before: "Lake");

        await Expect(Texts(page, "Trails")).ToHaveTextAsync(["North", "Ridge", "Creek", "South"]);
        await Expect(Texts(page, "Archive")).ToHaveTextAsync(["Summit", "Lake"]);
        await Expect(Rows(page)).ToHaveTextAsync(["Falls"]);
        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Wishlist", Exact = true })
            .Locator(".tb-sortable__content")).ToHaveTextAsync(["Pass"]);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Tree("Trails").MoveToListAsync(["North", "Ridge"], "Elsewhere"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Tree("Trails").DragToListAsync(["North", "Ridge"], "Archive", before: "Nowhere"));
    }

    // Presses the row or handle, moves onto the target at this height, checks what shows, and lets go.
    private static async Task DragAsync(IPage page, ILocator from, ILocator target, float at, Func<Task> whileOver,
        float? x = null)
    {
        var start = (await from.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(start.X + start.Width / 2, start.Y + start.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(start.X + start.Width / 2, start.Y + start.Height / 2 + 8, new() { Steps = 2 });
        var to = (await target.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(x ?? to.X + to.Width / 2, to.Y + to.Height * at, new() { Steps = 10 });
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
        var page = await OpenAsync(browser, "/tree-move-group");
        await Expect(page.Locator(".tb-tree:not([data-ready])")).ToHaveCountAsync(0);
        await Expect(page.Locator(".tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=grid]:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    private static ILocator Texts(IPage page, string tree) =>
        page.Locator($".tb-tree[aria-label={tree}] [role=treeitem] [data-part=text]");

    private static ILocator Row(IPage page, string tree, string row) =>
        page.Locator($".tb-tree[aria-label={tree}] [role=treeitem][data-text='{row}']");

    private static ILocator Handle(IPage page, string row) => Row(page, "Trails", row)
        .GetByRole(AriaRole.Button, new() { Name = $"Move {row}", Exact = true });

    private static ILocator Rows(IPage page) =>
        page.Locator("table[aria-label=Inbox] > tbody > tr[data-part=row] > td[data-column]");

    private static ILocator GridHandle(IPage page, string row) => page.Locator("table[aria-label=Inbox]")
        .GetByRole(AriaRole.Button, new() { Name = $"Move {row}", Exact = true });

    private static ILocator WishlistHandle(IPage page, string item) =>
        page.GetByRole(AriaRole.List, new() { Name = "Wishlist", Exact = true })
            .GetByRole(AriaRole.Button, new() { Name = $"Move {item}", Exact = true });

    private static ILocator Said(IPage page) => page.Locator("[data-part=announcer] [role=status] p").Last;
}
