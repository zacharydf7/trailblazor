using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class KanbanVirtualizeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Backlog(IPage page) =>
        page.GetByRole(AriaRole.List, new() { Name = "Backlog", Exact = true });

    private static ILocator Card(IPage page, string card) =>
        page.Locator($".tb-kanban [data-part=item][data-text='{card}']");

    private static ILocator Handle(IPage page, string card) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Move {card}", Exact = true });

    // Backlog holds two thousand cards, Check marker 1 to Check marker 2000, in a board that scrolls.
    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/long-columns");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldDrawOnlyTheCardsNearTheView_WhenAColumnHoldsTwoThousand(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var board = page.Tb().Kanban("Survey work").Element;
        await Expect(Card(page, "Check marker 1")).ToHaveAttributeAsync("aria-setsize", "2000");
        Assert.InRange(await Backlog(page).Locator(":scope > [data-part=item]").CountAsync(), 5, 60);

        await board.EvaluateAsync("board => board.scrollTop = board.scrollHeight");

        await Expect(Card(page, "Check marker 2000")).ToBeInViewportAsync();
        await Expect(Card(page, "Check marker 2000")).ToHaveAttributeAsync("aria-posinset", "2000");
        await Expect(Card(page, "Check marker 1")).ToHaveCountAsync(0);
        Assert.InRange(await Backlog(page).Locator(":scope > [data-part=item]").CountAsync(), 5, 60);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldDrawAndFocusTheCard_WhenEndAndHomeMoveItWhereNoCardsAreDrawn(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Handle(page, "Check marker 3").FocusAsync();

        await page.Keyboard.PressAsync("End");
        await Expect(Card(page, "Check marker 3")).ToHaveAttributeAsync("aria-posinset", "2000");
        await Expect(Handle(page, "Check marker 3")).ToBeFocusedAsync();
        await Expect(Handle(page, "Check marker 3")).ToBeInViewportAsync();
        await page.Keyboard.PressAsync("Home");

        await Expect(Card(page, "Check marker 3")).ToHaveAttributeAsync("aria-posinset", "1");
        await Expect(Handle(page, "Check marker 3")).ToBeFocusedAsync();
        await Expect(Handle(page, "Check marker 3")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldKeepTheFocusedCardAndMoveIt_WhenTheBoardIsScrolledAway(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var board = page.Tb().Kanban("Survey work").Element;
        await Handle(page, "Check marker 2").FocusAsync();

        await board.EvaluateAsync("board => board.scrollTop = board.scrollHeight");
        await Expect(Card(page, "Check marker 2000")).ToBeInViewportAsync();
        await Expect(Handle(page, "Check marker 2")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(Card(page, "Check marker 2")).ToHaveAttributeAsync("aria-posinset", "3");
        await Expect(Handle(page, "Check marker 2")).ToBeFocusedAsync();
        await Expect(Handle(page, "Check marker 2")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldMoveACardToTheEndOfALongColumnAndFocusIt_WhenItsMenuIsUsedByKey(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Handle(page, "Rebuild the stile").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Backlog", Exact = true }).PressAsync("Enter");

        await Expect(Backlog(page).Locator("[data-text='Rebuild the stile']"))
            .ToHaveAttributeAsync("aria-posinset", "2001");
        await Expect(Handle(page, "Rebuild the stile")).ToBeFocusedAsync();
        await Expect(Handle(page, "Rebuild the stile")).ToBeInViewportAsync();
        Assert.Empty(await page.Tb().Kanban("Survey work").CardsAsync("Surveying"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldMoveACardToTheEndOfALongColumnAndFocusIt_WhenItsMenuIsClicked(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Handle(page, "Clear the culvert").ClickAsync();

        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Move to Backlog", Exact = true }).ClickAsync();

        await Expect(Backlog(page).Locator("[data-text='Clear the culvert']"))
            .ToHaveAttributeAsync("aria-posinset", "2001");
        await Expect(Handle(page, "Clear the culvert")).ToBeFocusedAsync();
        await Expect(Handle(page, "Clear the culvert")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldDropACardDeepInALongColumn_WhenTheBoardScrollsUnderTheDrag(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var board = page.Locator(".tb-kanban");
        var box = (await board.BoundingBoxAsync())!;
        var handle = (await Handle(page, "Rebuild the stile").BoundingBoxAsync())!;
        var backlog = (await Backlog(page).BoundingBoxAsync())!;
        var x = backlog.X + backlog.Width / 2;
        await page.Mouse.MoveAsync(handle.X + handle.Width / 2, handle.Y + handle.Height / 2);
        await page.Mouse.DownAsync();

        // Held near the board's lower edge, the drag scrolls the board, leaving the card it started from far above.
        await page.Mouse.MoveAsync(x, box.Y + box.Height - 8, new() { Steps = 10 });
        await board.EvaluateAsync("board => new Promise(done => { const check = () => board.scrollTop > 1500 ? "
            + "done() : requestAnimationFrame(check); check(); })");
        await page.Mouse.MoveAsync(x, box.Y + box.Height / 2, new() { Steps = 5 });
        await Expect(Card(page, "Rebuild the stile")).ToBeAttachedAsync();
        var target = await Backlog(page).EvaluateAsync<string>("(list, y) => [...list.querySelectorAll("
            + "':scope > [data-part=item]')].find(item => item.getBoundingClientRect().top > y)"
            + ".getAttribute('aria-posinset')", (double)(box.Y + box.Height / 2));
        var card = Backlog(page).Locator($"[aria-posinset='{target}']");
        var onto = (await card.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(x, onto.Y + onto.Height / 4, new() { Steps = 3 });
        await page.Mouse.UpAsync();

        await Expect(Backlog(page).Locator("[data-text='Rebuild the stile']"))
            .ToHaveAttributeAsync("aria-posinset", target);
        Assert.True(int.Parse(target) > 20, $"The card was dropped at {target}, near the column's top.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SortableLocator_ShouldMoveACardToAPlaceAmongAllItsCards_WhenTheColumnIsScrolled(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var backlog = page.Tb().Kanban("Survey work").Column("Backlog");
        await page.Locator(".tb-kanban").EvaluateAsync("board => board.scrollTop = 68 * 1000");
        await Expect(Card(page, "Check marker 1003")).ToBeInViewportAsync();

        await backlog.MoveAsync("Check marker 1003", 1000);
        await Expect(Card(page, "Check marker 1003")).ToHaveAttributeAsync("aria-posinset", "1001");
        await backlog.MoveAsync("Check marker 1005", 1999);

        await Expect(Card(page, "Check marker 1005")).ToHaveAttributeAsync("aria-posinset", "2000");
    }
}
