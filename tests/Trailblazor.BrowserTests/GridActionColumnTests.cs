using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridActionColumnTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldBeOneTabStopPerRowWithArrowsBetweenItsActions_WhenTheGridHasNoCellNavigation(
        string browser)
    {
        var page = await OpenGridAsync(browser, "");
        await page.Locator("#before").FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        await Expect(Button(page, "Edit Hike 1")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Button(page, "Copy Hike 1")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Button(page, "Delete Hike 1")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(Button(page, "Edit Hike 2")).ToBeFocusedAsync();
        // Leaving a row puts its stop back on its first action.
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Button(page, "Edit Hike 1")).ToBeFocusedAsync();

        // The arrows pass over an action that's off, as Archive is for Hike 3.
        await Button(page, "Copy Hike 3").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Button(page, "Delete Hike 3")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldLeaveTheGridOneTabStopAndKeepTheArrowsInARow_WhenTheGridHasCellNavigation(
        string browser)
    {
        var page = await OpenGridAsync(browser, "?cells=true");
        var actions = page.Locator("tr[data-key='1'] td[data-column=actions]");
        await page.GetByRole(AriaRole.Gridcell, new() { Name = "Hike 1", Exact = true }).ClickAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(actions).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(Button(page, "Edit Hike 1")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Button(page, "Copy Hike 1")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(actions).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.Locator("tr[data-key='2'] td[data-column=actions]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("#after")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldMoveWhatDoesntFitIntoAMenuNamedForTheRow_WhenTheGridIsNarrow(string browser)
    {
        var page = await OpenGridAsync(browser, "?width=20rem");
        var more = page.GetByRole(AriaRole.Button, new() { Name = "More actions for Hike 2", Exact = true });

        await more.ClickAsync();
        await page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete Hike 2", Exact = true }).ClickAsync();

        await Expect(page.Locator("#chosen")).ToHaveTextAsync("Delete Hike 2");
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new() { Name = "More", Exact = true }).CountAsync());
        Assert.Equal(0, await CrowdedRowsAsync(page));

        await page.Locator("#box").EvaluateAsync("box => box.style.inlineSize = '60rem'");

        await Expect(more).ToHaveCountAsync(0);
        await Expect(Button(page, "Delete Hike 2")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldFitEveryRowFromOneMeasure_WhenTheGridNarrowsAndWidens(string browser)
    {
        var page = await OpenGridAsync(browser, "");

        foreach (var width in new[] { "24rem", "18rem", "40rem", "16rem" })
        {
            await page.Locator("#box").EvaluateAsync("(box, width) => box.style.inlineSize = width", width);
            await page.WaitForFunctionAsync(Measured);
            await page.WaitForFunctionAsync(NoneCrowded);

            // Rows that show the same actions fit them the same way, so the last row's buttons match the first's. Both
            // counts are read at once, since the rows can still be changing.
            var shown = await page.EvaluateAsync<int[]>("""
                () => ['2', '100'].map(key =>
                    document.querySelectorAll(`tr[data-key='${key}'] [data-part=actions] > button`).length)
                """);
            Assert.Equal(shown[0], shown[1]);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldLeaveNoRowCrowded_WhenTheGridNarrowsAFewPixelsAtATime(string browser)
    {
        var page = await OpenGridAsync(browser, "?width=32rem");

        // Steps smaller than the gap between two actions, so one lands where the actions would fit only without it.
        for (var width = 512; width >= 256; width -= 3)
        {
            await page.Locator("#box").EvaluateAsync("(box, width) => box.style.inlineSize = width + 'px'", width);
            await page.WaitForFunctionAsync(NoneCrowded, null, new() { Timeout = 5000 });
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldGiveAHiddenActionsRoomToTheRowsNextOnes_WhenTheRowHidesItsFirstAction(
        string browser)
    {
        var page = await OpenGridAsync(browser, "?cancel=true");
        var shown = page.Locator("tr[data-key='2'] [data-part=actions] > button");

        for (var rem = 40; rem >= 10; rem--)
        {
            await page.Locator("#box").EvaluateAsync("(box, width) => box.style.inlineSize = width", $"{rem}rem");
            await page.WaitForFunctionAsync(Measured);
            // The menu's button sits in its own wrapper, so only the actions shown as buttons count here.
            if (await shown.CountAsync() == 1 && await Button(page, "Cancel the hike Hike 2").IsVisibleAsync())
            {
                // Hike 1 hides the long first action, so the room it leaves goes to the next.
                await Expect(Button(page, "Edit Hike 1")).ToBeVisibleAsync();
                return;
            }
        }

        Assert.Fail("No width left Hike 2 with only its first action and its menu.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ActionColumn_ShouldMeasureNewActionsAgain_WhenTheAppBringsBackOnesJustTheSame(string browser)
    {
        var page = await OpenGridAsync(browser, "?width=30rem");
        await page.WaitForFunctionAsync(Measured);
        var shown = page.Locator("tr[data-key='1'] [data-part=actions] > button");
        var before = await shown.AllInnerTextsAsync();

        await page.Locator("#drop").ClickAsync();
        await Expect(page.Locator("[data-ruler-action]")).ToHaveCountAsync(0);
        await page.WaitForFunctionAsync(Measured);
        await page.Locator("#drop").ClickAsync();

        Assert.NotEmpty(before);
        await Expect(shown).ToHaveTextAsync(before.ToArray());
    }

    // Without OpenGridAsync, so the helper has to wait out the first measure itself.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseRowActionAsync_ShouldChooseTheActionWhereverItShows_WhenTheGridIsWideOrNarrow(
        string browser)
    {
        foreach (var query in new[] { "", "?width=20rem" })
        {
            var page = await OpenAsync(browser, "/grid-action-column" + query);
            var grid = page.Tb().Grid("Hikes");

            await grid.ChooseRowActionAsync("Hike 2", "Delete");

            await Expect(page.Locator("#chosen")).ToHaveTextAsync("Delete Hike 2");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                grid.ChooseRowActionAsync("Hike 3", "Archive"));
            Assert.Contains("is off", error.Message);
            error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                grid.ChooseRowActionAsync("Hike 3", "Share"));
            Assert.Contains("shows no action labeled", error.Message);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowActionsAsync_ShouldReportTheLoadingActionAndRefuseIt_WhenTheGridIsWideOrNarrow(string browser)
    {
        foreach (var query in new[] { "", "?width=20rem" })
        {
            var page = await OpenAsync(browser, "/grid-action-column" + query);
            var grid = page.Tb().Grid("Hikes");

            var actions = await grid.RowActionsAsync("Hike 4");

            Assert.Equal([new("Edit", false, false), new("Copying the hike", false, true), new("Share", false, false),
                new("Archive", false, false), new RowActionInfo("Delete", false, false)], actions);
            // At 20rem the loading action is in the menu.
            var copying = Button(page, "Copying the hike Hike 4");
            Assert.Equal(query == "", await copying.IsVisibleAsync());
            if (query == "")
            {
                await Expect(copying.Locator("[data-part=label]")).ToHaveCSSAsync("opacity", "1");
            }

            foreach (var label in new[] { "Copying the hike", "Copy" })
            {
                var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    grid.ChooseRowActionAsync("Hike 4", label));
                Assert.Contains("is loading", error.Message);
            }

            await Expect(page.Locator("#chosen")).ToHaveTextAsync("");
        }
    }

    // Until the script measures, every action shows as a button, so choosing one then could hit a button that is
    // about to move into the menu.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseRowActionAsync_ShouldWaitForTheFirstMeasure_WhenTheColumnsScriptIsSlow(string browser)
    {
        var (page, script) = await OpenWithAScriptHeldAsync(browser, "/grid-action-column?width=20rem",
            "**/action-column.*js");

        var choosing = page.Tb().Grid("Hikes").ChooseRowActionAsync("Hike 2", "Delete");
        await Task.WhenAny(choosing, Task.Delay(1000, TestContext.Current.CancellationToken));
        Assert.False(choosing.IsCompleted);
        script.SetResult();
        await choosing;

        await Expect(page.Locator("#chosen")).ToHaveTextAsync("Delete Hike 2");
        Assert.Equal(1, await page.GetByRole(AriaRole.Button, new() { Name = "More actions for Hike 2", Exact = true })
            .CountAsync());
    }

    // The arrow keys work once the column's script has attached, which data-ready marks.
    private async Task<IPage> OpenGridAsync(string browser, string query)
    {
        var page = await OpenAsync(browser, "/grid-action-column" + query);
        await Expect(page.Locator("[data-part=actions-ruler]")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    // A row whose buttons run past the end of its cell.
    private const string CountCrowded =
        "groups => [...groups].filter(group => group.scrollWidth > group.clientWidth + 1).length";

    private const string NoneCrowded =
        $"() => ({CountCrowded})(document.querySelectorAll('[data-part=actions]')) === 0";

    // Waits three frames for the script to hear of the new width and measure it, then until the rows show that measure.
    private const string Measured = """
        () => new Promise(done => {
            const check = () => [...document.querySelectorAll('[data-part=actions-ruler]')]
                .every(ruler => ruler.dataset.measured === ruler.dataset.shown) ? done(true) : requestAnimationFrame(check);
            requestAnimationFrame(() => requestAnimationFrame(() => requestAnimationFrame(check)));
        })
        """;

    private static Task<int> CrowdedRowsAsync(IPage page) =>
        page.Locator("[data-part=actions]").EvaluateAllAsync<int>(CountCrowded);
}
