namespace Trailblazor.BrowserTests;

public class GridScrollTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The docs page draws many grids before the readings, which on a slow link can take more than five seconds.
    private const float ReadingsLoadTimeout = 15_000;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldScrollToARowClearOfTheHeader_WhenItIsntDrawnYet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Readings", Exact = true });
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToBeVisibleAsync(new() { Timeout = ReadingsLoadTimeout });
        await Expect(table.Locator("tr[data-key='5000']")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Go to reading 5000" }).ClickAsync();

        await Expect(table.Locator("tr[data-key='5000']")).ToBeInViewportAsync();
        var readings = await table.ElementHandleAsync();
        const string Clear = """
            table => {
                const row = table.querySelector("tr[data-key='5000']");
                const box = row?.getBoundingClientRect();
                return row?.contains(document.elementFromPoint(box.left + 4, box.top + 4)) ?? false;
            }
            """;
        await page.WaitForFunctionAsync(Clear, readings, new() { Timeout = 5000 });
        // The grid holds a scrolled-to row until its rows have been still for a second, so the check waits past that.
        await page.WaitForTimeoutAsync(1500);
        Assert.True(await readings.EvaluateAsync<bool>(Clear));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldLeaveTheScrollToThePerson_WhenTheyScrollAwayFromARowScrolledTo(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Readings", Exact = true });
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToBeVisibleAsync(new() { Timeout = ReadingsLoadTimeout });
        await page.GetByRole(AriaRole.Button, new() { Name = "Go to reading 5000" }).ClickAsync();
        var row = table.Locator("tr[data-key='5000']");
        await Expect(row).ToBeInViewportAsync();

        var box = (await row.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.WheelAsync(0, 3000);

        await Expect(row).Not.ToBeInViewportAsync();
        // The grid holds a scrolled-to row until its rows have been still for a second, so the check waits past that.
        await page.WaitForTimeoutAsync(1500);
        await Expect(row).Not.ToBeInViewportAsync();
    }

    // A provider's grid keeps Virtualize's guess at its rows' height until it scrolls, and the tall grid's rows are
    // taller than the guess.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldReachTheLastRowAndComeBack_WhenControlEndAndHomeArePressedRightAfterLoad(
        string browser)
    {
        var page = await OpenAsync(browser, "/virtual-sizes");
        foreach (var name in new[] { "Small numbers", "Medium numbers", "Large numbers", "Tall numbers" })
        {
            var grid = page.GetByRole(AriaRole.Grid, new() { Name = name });
            await grid.Locator("tr[aria-rowindex='2'] td[data-column=Number]").ClickAsync();

            await page.Keyboard.PressAsync("Control+End");
            var last = grid.Locator("tr[aria-rowindex='5001'] td[data-column=double]");
            await Expect(last).ToBeFocusedAsync();
            // Virtualize can redraw the rows once it measures them, and the grid holds the row until they have been
            // still for a second, so the check waits past that.
            await page.WaitForTimeoutAsync(1500);
            await Expect(last).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Control+Home");
            await Expect(grid.Locator("thead th").First).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            await Expect(grid.Locator("tr[aria-rowindex='2'] td[data-column=Number]")).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task VirtualRows_ShouldScrollToARowClearOfTheHeader_WhenTheRowsAreTallerThanTheGridsSize(string browser) =>
        ScrollToATallRowAsync(browser, restFirst: true);

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task VirtualRows_ShouldScrollToARowClearOfTheHeader_WhenTheRowsAreTallAndThePageHasJustScrolled(
        string browser) => ScrollToATallRowAsync(browser, restFirst: false);

    private async Task ScrollToATallRowAsync(string browser, bool restFirst)
    {
        var page = await OpenAsync(browser, "/virtual-sizes");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Tall list" });
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToBeVisibleAsync();
        // Notes each place the page is at, frame by frame, since on macOS WebKit it has gone back to its top (#632).
        await page.EvaluateAsync("""
            () => {
                window.pagePlaces = [];
                let last;
                const note = what => window.pagePlaces.push(`${Math.round(performance.now())} ms ${what} ${scrollY}`);
                const look = () => {
                    if (scrollY !== last) {
                        last = scrollY;
                        note('at');
                    }

                    requestAnimationFrame(look);
                };
                look();
                addEventListener('scroll', () => note('scroll event at'));
                addEventListener('click', () => note('click at'), true);
            }
            """);
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Go to number 4999" });
        if (restFirst)
        {
            await button.ScrollIntoViewIfNeededAsync();
            await page.WaitForTimeoutAsync(500);
        }

        await button.ClickAsync();

        var row = table.Locator("tr[aria-rowindex='5000']");
        await Expect(row).ToBeAttachedAsync();
        // The grid holds a scrolled-to row until its rows have been still for a second, so the check waits past that.
        await page.WaitForTimeoutAsync(1500);
        // Says what covers the row's corner and where the row, its box and the page are, or nothing when it's clear.
        var covered = await row.EvaluateAsync<string>("""
            row => {
                const box = row.getBoundingClientRect();
                const top = document.elementFromPoint(box.left + 4, box.top + 4);
                const scroll = row.closest('[data-part=scroll]').getBoundingClientRect();
                return row.contains(top) ? '' : `${top?.outerHTML.slice(0, 80) ?? 'nothing'} is at the row's corner: `
                    + `the row is at ${box.top} to ${box.bottom}, its box at ${scroll.top} to ${scroll.bottom}, and the `
                    + `window ends at ${innerHeight}. The page: ${window.pagePlaces.join(', ')}; now at ${scrollY}`;
            }
            """);
        Assert.True(covered == "", covered);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToAsync_ShouldScrollOnceTheScriptArrives_WhenCalledBefore(string browser)
    {
        var (page, script) = await OpenWithAScriptHeldAsync(browser, "/virtual-sizes", "**/data-grid.*js");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Tall list" });
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Go to number 4999" }).ClickAsync();

        script.SetResult();

        await Expect(table.Locator("tr[aria-rowindex='5000']")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldLeaveTheScrollToThePerson_WhenTheyScrollAwayBeforeControlEndArrives(
        string browser) => await ScrollAwayFromControlEndAsync(await OpenAsync(browser, "/virtual-sizes"));

    // On a slow computer the last row can come before the wheel, and focusing it scrolls the page, so the wheel's event
    // lands beside the box it scrolls. Chromium alone can slow its own processor.
    [Theory, InlineData("chromium")]
    public async Task CellNavigation_ShouldLeaveTheScrollToThePerson_WhenTheyScrollAwayOnASlowComputer(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-sizes");
        var cdp = await page.Context.NewCDPSessionAsync(page);
        await cdp.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 20 });
        await ScrollAwayFromControlEndAsync(page);
    }

    private static async Task ScrollAwayFromControlEndAsync(IPage page)
    {
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Tall numbers" });
        await grid.Locator("tr[aria-rowindex='2'] td[data-column=Number]").ClickAsync();

        await page.EvaluateAsync("""
            () => {
                const isLast = element => element.closest('tr')?.ariaRowIndex === '5001';
                document.addEventListener('wheel',
                    () => window.rowCameFirst ??= isLast(document.activeElement), { capture: true });
            }
            """);
        await page.Keyboard.PressAsync("Control+End");
        await page.Mouse.WheelAsync(0, -60000);

        // The grid gives up on a row that hasn't come after five seconds, so the check waits past that.
        await page.WaitForTimeoutAsync(6500);
        // The last row stays out of sight. A row that came before the wheel keeps the focus it took. Otherwise focus
        // stays where the wheel left it: on the page, or on the first row's cell if it's still drawn.
        Assert.True(await grid.EvaluateAsync<bool>("""
            grid => {
                const box = grid.closest('[data-part=scroll]').getBoundingClientRect();
                const last = grid.querySelector("tr[aria-rowindex='5001']")?.getBoundingClientRect();
                const focused = document.activeElement;
                return (!last || last.top >= Math.min(box.bottom, innerHeight) || last.bottom <= Math.max(box.top, 0))
                    && (window.rowCameFirst || !grid.contains(focused) || focused.closest('tr')?.ariaRowIndex === '2');
            }
            """));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldLeaveFocusOutsideTheGrid_WhenThePageIsClickedBeforeControlEndArrives(
        string browser)
    {
        var page = await OpenAsync(browser, "/virtual-sizes");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Tall numbers" });
        await grid.Locator("tr[aria-rowindex='2'] td[data-column=Number]").ClickAsync();
        var text = (await page.GetByText("Taller rows").BoundingBoxAsync())!;

        await page.Keyboard.PressAsync("Control+End");
        await page.Mouse.ClickAsync(text.X + 4, text.Y + text.Height / 2);

        // The grid gives up on a row that hasn't come after five seconds, so the check waits past that.
        await page.WaitForTimeoutAsync(6500);
        Assert.False(await grid.EvaluateAsync<bool>("grid => grid.contains(document.activeElement)"));
    }
}
