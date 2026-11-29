using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridPinnedRowsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<ILocator> OpenGridAsync(string browser, string name, string path = "/grid-pinned-rows")
    {
        var page = await OpenAsync(browser, path);
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = name, Exact = true });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid }))
            .ToHaveAttributeAsync("data-ready", "");
        return grid;
    }

    // How far the row sits outside the box the rows scroll in, or 0 when it's inside.
    private const string Outside = """
        row => {
            const box = row.closest('[data-part=scroll]').getBoundingClientRect();
            const rect = row.getBoundingClientRect();
            return Math.max(0, box.top - rect.top, rect.bottom - box.bottom);
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedRows_ShouldStayInView_WhenTheRowsScrollToEitherEnd(string browser)
    {
        var grid = await OpenGridAsync(browser, "Pinned legs");
        var scroll = grid.Locator("xpath=ancestor::*[@data-part='scroll'][1]");
        var top = grid.Locator("thead [data-part=pinned-row]");
        var bottom = grid.Locator("tfoot [data-part=pinned-row]");

        await scroll.EvaluateAsync("box => box.scrollTop = box.scrollHeight");

        Assert.Equal(0, await top.EvaluateAsync<double>(Outside), 0.5);
        Assert.Equal(0, await bottom.EvaluateAsync<double>(Outside), 0.5);
        await scroll.EvaluateAsync("box => box.scrollTop = 0");
        Assert.Equal(0, await top.EvaluateAsync<double>(Outside), 0.5);
        Assert.Equal(0, await bottom.EvaluateAsync<double>(Outside), 0.5);
        Assert.True(await grid.Locator("tbody tr").Nth(10).EvaluateAsync<double>(Outside) > 0,
            "The rows don't overflow their box, so nothing scrolled.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedRows_ShouldBeReadByTheHelpersAndTakeTheRowsShade_WhenShown(string browser)
    {
        var grid = await OpenGridAsync(browser, "Pinned legs");
        var helper = grid.Page.Tb().Grid("Pinned legs");
        var cell = grid.Locator("thead [data-part=pinned-row] td[data-column=Name]");

        await cell.Locator("xpath=..").EvaluateAsync(
            "row => row.style.setProperty('--_tb-data-grid-row-shade', 'rgb(200, 0, 0)')");

        Assert.Equal([["Target", "5.0"]], await helper.PinnedTopRowsAsync());
        Assert.Equal([["Budget", "250.0"]], await helper.PinnedBottomRowsAsync());
        Assert.Equal(30, await helper.RowCountAsync());
        Assert.Contains("rgb(200, 0, 0)",
            await cell.EvaluateAsync<string>("cell => getComputedStyle(cell).backgroundImage"));
    }

    // Whether the cell's text shows whole on one line: neither wrapped nor cut short by a clip.
    private const string OnOneLine = """
        cell => {
            const range = cell.ownerDocument.createRange();
            range.selectNodeContents(cell);
            const tops = new Set([...range.getClientRects()].filter(rect => rect.width > 1)
                .map(rect => Math.round(rect.top)));
            const clipped = [cell, ...cell.querySelectorAll('*')].some(element =>
                getComputedStyle(element).overflowX === 'hidden' && element.scrollWidth > element.clientWidth + 1);
            return tops.size === 1 && !clipped;
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FitToContent_ShouldFitThePinnedRowsText_WhenItIsTheColumnsLongest(string browser)
    {
        var grid = await OpenGridAsync(browser, "Resizable pinned legs", "/grid-pinned-rows-fit");
        var cell = grid.Locator("thead [data-part=pinned-row] td[data-column=Name]");
        var header = grid.Locator("thead th[data-column=Name]");
        for (var step = 0; step < 8; step++)
        {
            await grid.Tb().Menu("Options for Name").ChooseAsync("Make Name narrower");
        }

        await Expect(header).ToHaveAttributeAsync("style", new Regex("width"));
        var wrapped = !await cell.EvaluateAsync<bool>(OnOneLine);
        var before = await header.GetAttributeAsync("style");
        await grid.Tb().Menu("Options for Name").ChooseAsync("Fit Name to its content");
        await Expect(header).Not.ToHaveAttributeAsync("style", before ?? "");

        Assert.True(wrapped, "The pinned row's text showed whole before the column was fitted.");
        Assert.True(await cell.EvaluateAsync<bool>(OnOneLine));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKeys_ShouldReachThePinnedRows_WhenCellNavigationIsOn(string browser)
    {
        var grid = await OpenGridAsync(browser, "Pinned legs");
        await grid.Locator("tbody td[data-column=Name]").First.ClickAsync();
        var page = grid.Page;

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(grid.Locator("thead [data-part=pinned-row] td[data-column=Name]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(grid.Locator("tbody td:focus")).ToHaveTextAsync("Leg 1");
        await page.Keyboard.PressAsync("Control+End");
        await Expect(grid.Locator("tfoot [data-part=totals] td[data-column=LengthKm]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(grid.Locator("tfoot [data-part=pinned-row] td[data-column=LengthKm]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(grid.Locator("tbody td:focus")).ToHaveTextAsync("15.0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKeys_ShouldReachThePinnedRowsAndTheRowsBetween_WhenTheGridDrawsOnlyTheRowsInView(
        string browser)
    {
        var grid = await OpenGridAsync(browser, "Virtual pinned legs");
        // Keys from the header, since Virtualize can draw a clicked row again as it settles and drop its focus.
        await grid.Locator("[tabindex='0']").FocusAsync();
        var page = grid.Page;
        var pinnedTop = grid.Locator("thead [data-part=pinned-row] td[data-column=Name]");

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(pinnedTop).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(grid.Locator("tbody td:focus")).ToHaveTextAsync("Leg 1");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(pinnedTop).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Control+End");
        await Expect(grid.Locator("tfoot [data-part=pinned-row] td[data-column=LengthKm]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(grid.Locator("tbody td:focus")).ToHaveTextAsync("15.0");
    }
}
