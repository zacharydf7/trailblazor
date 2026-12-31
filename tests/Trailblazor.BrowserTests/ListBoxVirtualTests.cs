using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ListBoxVirtualTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator ListBox(IPage page, string name) =>
        page.GetByRole(AriaRole.Listbox, new() { Name = name, Exact = true });

    private static ILocator Active(ILocator list) => list.Locator("[role=option][data-active]");

    private async Task<(IPage Page, ILocator List)> OpenAndFocusAsync(string browser, string name)
    {
        var page = await OpenAsync(browser, "/listbox-virtual");
        var list = ListBox(page, name);
        await Expect(list).ToHaveAttributeAsync("data-ready", "");
        await list.FocusAsync();
        return (page, list);
    }

    private static async Task ActiveIsAsync(ILocator list, string text)
    {
        await Expect(Active(list)).ToHaveTextAsync(text);
        await Expect(Active(list)).ToBeInViewportAsync();
        var id = await Active(list).GetAttributeAsync("id");
        await Expect(list).ToHaveAttributeAsync("aria-activedescendant", id!);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldReachEveryOptionWithTheKeys_WhenOnlyThoseInViewAreDrawn(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Trail");
        var chosen = page.GetByLabel("Trail chosen", new() { Exact = true });

        await ActiveIsAsync(list, "Trail 1510");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(chosen).ToHaveTextAsync("Trail 1511");
        await page.Keyboard.PressAsync("Home");
        await Expect(chosen).ToHaveTextAsync("Trail 1");
        await page.Keyboard.PressAsync("End");
        // The last trail is closed, so the keys stop at the one before it.
        await Expect(chosen).ToHaveTextAsync("Trail 1999");
        await ActiveIsAsync(list, "Trail 1999");
        await page.Keyboard.TypeAsync("trail 12");
        await Expect(chosen).ToHaveTextAsync("Trail 12");
        await ActiveIsAsync(list, "Trail 12");

        Assert.InRange(await list.GetByRole(AriaRole.Option).CountAsync(), 5, 80);
        await Expect(Active(list)).ToHaveAttributeAsync("aria-posinset", "12");
        await Expect(Active(list)).ToHaveAttributeAsync("aria-setsize", "2000");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldMoveOnFromTheChosenOption_WhenKeysArePressedBeforeItIsDrawn(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Trail");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(page.GetByLabel("Trail chosen", new() { Exact = true })).ToHaveTextAsync("Trail 1512");
        await ActiveIsAsync(list, "Trail 1512");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldGoToTheChosenOption_WhenCodeChangedItWhileFocusWasAway(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Trail");
        await ActiveIsAsync(list, "Trail 1510");

        await page.GetByRole(AriaRole.Button, new() { Name = "Suggest" }).ClickAsync();
        await Expect(page.GetByLabel("Trail chosen", new() { Exact = true })).ToHaveTextAsync("Trail 1910");
        await list.FocusAsync();

        await ActiveIsAsync(list, "Trail 1910");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ListBox_ShouldMoveOnFromTheActiveOption_WhenItWasScrolledOutOfThePage(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Season pass");
        await page.Keyboard.PressAsync("ArrowDown");
        await ActiveIsAsync(list, "Trail 2");

        await list.EvaluateAsync("list => list.scrollTop = list.scrollHeight");
        await Expect(list.GetByRole(AriaRole.Option, new() { Name = "Trail 1999", Exact = true })).ToBeVisibleAsync();
        await Expect(list).Not.ToHaveAttributeAsync("aria-activedescendant", new System.Text.RegularExpressions.Regex("."));
        await page.Keyboard.PressAsync("ArrowDown");

        await ActiveIsAsync(list, "Trail 3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldToggleTheActiveOption_WhenItWasScrolledOutOfThePage(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Season pass");
        await page.Keyboard.PressAsync("ArrowDown");
        await ActiveIsAsync(list, "Trail 2");
        async Task ScrollAwayAsync()
        {
            await list.EvaluateAsync("list => list.scrollTop = list.scrollHeight");
            await Expect(Active(list)).ToHaveCountAsync(0);
        }

        await ScrollAwayAsync();
        await page.Keyboard.PressAsync("Space");
        await ActiveIsAsync(list, "Trail 2");
        await Expect(Active(list)).ToHaveAttributeAsync("aria-selected", "true");

        await ScrollAwayAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Suggest" }).FocusAsync();
        await list.FocusAsync();
        await ActiveIsAsync(list, "Trail 2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldChooseTheWholeRangeAsOneChange_WhenMostOfItIsntInThePage(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Season pass");
        var chosen = page.GetByLabel("Trails on the pass");
        ILocator Trail(int number) =>
            list.GetByRole(AriaRole.Option, new() { Name = $"Trail {number}", Exact = true });

        await Trail(3).ClickAsync();
        await Expect(chosen).ToHaveTextAsync("1");
        await list.EvaluateAsync("list => list.scrollTop = list.scrollHeight");
        await Trail(1990).ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });

        // The nineteen closed trails between them are left out.
        await Expect(chosen).ToHaveTextAsync("1969");
        await Expect(page.GetByLabel("Changes")).ToHaveTextAsync("2");

        await page.Keyboard.PressAsync("Shift+End");
        await Expect(chosen).ToHaveTextAsync("1978");
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await Expect(chosen).ToHaveTextAsync("1980");

        // The first trail, unchosen with Space, is out of the page again once Shift+Space chooses back to it. Each key
        // waits for the one before it to reach its option.
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("Space");
        await Expect(chosen).ToHaveTextAsync("1979");
        await ActiveIsAsync(list, "Trail 1");
        await Expect(Active(list)).ToHaveAttributeAsync("aria-selected", "false");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Shift+Space");
        await Expect(chosen).ToHaveTextAsync("1980");
        await ActiveIsAsync(list, "Trail 1999");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiListBox_ShouldFilterAndChooseWhatItFinds_WhenTheMatchesWerentInThePage(string browser)
    {
        var (page, list) = await OpenAndFocusAsync(browser, "Season pass");
        var filter = page.GetByRole(AriaRole.Textbox, new() { Name = "Filter", Exact = true }).Last;
        await filter.FillAsync("199");

        await Expect(list.GetByRole(AriaRole.Option)).ToHaveCountAsync(12);
        await Expect(page.Locator("[data-part=result-count]").Last).ToHaveTextAsync("Results: 12");
        await page.Keyboard.PressAsync("ArrowDown");
        await ActiveIsAsync(list, "Trail 199");
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await Expect(page.GetByLabel("Trails on the pass")).ToHaveTextAsync("12");

        await filter.FillAsync("no such trail");
        await Expect(page.Locator("[data-part=no-results]").Last).Not.ToBeEmptyAsync();
        await filter.FillAsync("");
        await Expect(list).ToHaveAttributeAsync("data-count", "2000");
        await Expect(page.Locator("[data-part=no-results]").Last).ToBeEmptyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TransferList_ShouldMoveItemsOutOfThePage_WhenVirtualized(string browser)
    {
        var (page, available) = await OpenAndFocusAsync(browser, "Available");
        var report = page.Tb().TransferList("Report");
        var inReport = page.GetByLabel("Trails in the report");
        var chosen = ListBox(page, "Chosen");

        await report.MoveAsync("Trail 1234", "Trail 7");
        await Expect(inReport).ToHaveTextAsync("Trail 7, Trail 1234 of 2");
        Assert.Equal(["Trail 7", "Trail 1234"], await report.ChosenAsync());
        // Choosing Trail 7 last scrolled the list back to it, so its neighbor is in the page.
        await available.GetByRole(AriaRole.Option, new() { Name = "Trail 8", Exact = true }).DblClickAsync();
        await Expect(inReport).ToHaveTextAsync("Trail 7, Trail 1234, Trail 8 of 3");

        // The filter finds eleven, of which one is closed.
        var moveAll = page.GetByRole(AriaRole.Button, new() { Name = "Move all to Chosen" });
        await page.GetByLabel("Filter Available").FillAsync("trail 150");
        await Expect(available).ToHaveAttributeAsync("data-count", "11");
        await moveAll.ClickAsync();
        await Expect(inReport).ToHaveTextAsync("Trail 7, Trail 1234, Trail 8 of 13");
        await page.GetByLabel("Filter Available").FillAsync("");
        await Expect(available).ToHaveAttributeAsync("data-count", "1987");
        await moveAll.ClickAsync();
        await Expect(inReport).ToHaveTextAsync("Trail 7, Trail 1234, Trail 8 of 1980");
        await chosen.FocusAsync();
        await page.Keyboard.PressAsync("End");
        await ActiveIsAsync(chosen, "Trail 1999");
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        await Expect(Active(chosen)).ToHaveAttributeAsync("aria-posinset", "1978");
        await ActiveIsAsync(chosen, "Trail 1999");

        // With the last item moved away, no option is at the active one's place, so focus starts over at the top.
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Space");
        await page.GetByRole(AriaRole.Button, new() { Name = "Move to Available" }).ClickAsync();
        await Expect(inReport).ToHaveTextAsync("Trail 7, Trail 1234, Trail 8 of 1978");
        await chosen.FocusAsync();
        await ActiveIsAsync(chosen, "Trail 7");
    }
}
