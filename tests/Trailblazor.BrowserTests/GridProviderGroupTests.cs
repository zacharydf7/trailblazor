using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridProviderGroupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandGroupAsync_ShouldWaitForTheProvidersRows_WhenTheGroupOpens(string browser)
    {
        var page = await OpenAsync(browser, "/grid-provider-groups");
        var grid = page.Tb().Grid("Hikes");
        await Expect(page.Locator("[data-part=group-toggle]")).ToHaveCountAsync(2);

        await grid.ExpandGroupAsync("Region: North ridge");

        Assert.Equal([["Eagle Ridge", "North ridge"], ["Pine Hollow", "North ridge"]], await grid.RowsAsync());
    }

    // How far the heading and the box's scroll have moved from where they were, over the next 30 frames.
    internal const string MostMoved = """
        ([heading, box, top, scrollTop]) => new Promise(resolve => {
            let most = 0;
            let frames = 0;
            const look = () => {
                const moved = heading.getBoundingClientRect().top - box.getBoundingClientRect().top - top;
                most = Math.max(most, Math.abs(moved), Math.abs(box.scrollTop - scrollTop));
                if (++frames < 30) {
                    requestAnimationFrame(look);
                } else {
                    resolve(most);
                }
            };
            requestAnimationFrame(look);
        })
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GroupToggle_ShouldLoadTheRowsInPlace_WhenAGroupDeepInAVirtualizedGridOpens(string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-groups");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Camp log" });
        await Expect(grid.GetByRole(AriaRole.Button, new() { Name = "Day: 1 Rows: 50" })).ToBeVisibleAsync();
        var box = await page.Locator("[data-part=scroll]").Filter(new() { Has = grid }).ElementHandleAsync();
        // Down in steps to near day 150 of 200.
        for (var step = 1; step <= 5; step++)
        {
            await box.EvaluateAsync("(box, part) => box.scrollTop = box.scrollHeight * part", step * 0.148);
            await page.WaitForTimeoutAsync(100);
        }

        var toggle = grid.GetByRole(AriaRole.Button, new() { Name = "Day: 150 Rows: 50" });
        await toggle.EvaluateAsync("toggle => toggle.scrollIntoView({ block: 'center' })");
        var heading = await grid.Locator("tr[aria-rowindex='151']").ElementHandleAsync();
        Assert.Equal("group", await heading.GetAttributeAsync("data-part"));
        var top = await heading.EvaluateAsync<double>(
            "(heading, box) => heading.getBoundingClientRect().top - box.getBoundingClientRect().top", box);
        var scrollTop = await box.EvaluateAsync<double>("box => box.scrollTop");

        await toggle.ClickAsync();
        var first = grid.Locator("tr[data-key='7451']");
        await Expect(first).ToBeVisibleAsync();

        Assert.True(await page.EvaluateAsync<double>(MostMoved, new object[] { heading, box, top, scrollTop }) < 1.5);
        Assert.Equal("152", await first.GetAttributeAsync("aria-rowindex"));
        Assert.Equal("251", await grid.GetAttributeAsync("aria-rowcount"));
        var under = await first.EvaluateAsync<double>("(row, heading) => row.getBoundingClientRect().top "
            + "- heading.getBoundingClientRect().bottom", heading);
        Assert.InRange(under, -1.5, 1.5);
        var taller = await first.EvaluateAsync<double>("(row, heading) => row.getBoundingClientRect().height "
            + "- heading.getBoundingClientRect().height", heading);
        Assert.InRange(taller, -1.5, 1.5);
        await Expect(toggle).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(first.Locator("td[data-column=Id]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(toggle).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Refresh_ShouldKeepTheScrollAndTheRows_WhenAVirtualizedGridsGroupsAreOpen(string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-groups");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Camp log" });
        var box = page.Locator("[data-part=scroll]").Filter(new() { Has = grid });
        // The last day: its rows make the grid longer than its headings, so losing them would move the scroll.
        await Expect(grid.GetByRole(AriaRole.Button, new() { Name = "Day: 1 Rows: 50" })).ToBeVisibleAsync();
        await box.EvaluateAsync("box => box.scrollTop = box.scrollHeight");
        await grid.GetByRole(AriaRole.Button, new() { Name = "Day: 200 Rows: 50" }).ClickAsync();
        await Expect(grid.Locator("tr[data-key='9951']")).ToBeVisibleAsync();
        await box.EvaluateAsync("box => box.scrollTop = box.scrollHeight");
        var last = grid.Locator("tr[data-key='10000']");
        await Expect(last).ToBeVisibleAsync();
        var scrollTop = await box.EvaluateAsync<double>("box => box.scrollTop");
        // Every frame until both loads, 300 ms each, have answered.
        await page.EvaluateAsync("""
            () => {
                const row = document.querySelector("tr[data-key='10000']");
                window.gone = 0;
                const look = () => {
                    window.gone += row.isConnected ? 0 : 1;
                    requestAnimationFrame(look);
                };
                requestAnimationFrame(look);
            }
            """);

        await page.GetByRole(AriaRole.Button, new() { Name = "Refresh" }).ClickAsync();
        await Expect(page.Locator("#refreshes")).ToHaveTextAsync("1");

        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.gone"));
        Assert.Equal(scrollTop, await box.EvaluateAsync<double>("box => box.scrollTop"), 1.0);
        await Expect(last).ToBeVisibleAsync();
    }
}
