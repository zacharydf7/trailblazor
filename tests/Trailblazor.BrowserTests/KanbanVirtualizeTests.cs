using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class KanbanVirtualizeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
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
        var board = page.Tb().Kanban("Survey work").Kanban;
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
        var board = page.Tb().Kanban("Survey work").Kanban;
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
}
