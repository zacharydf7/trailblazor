using Deque.AxeCore.Playwright;

namespace Trailblazor.BrowserTests;

public class TableTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldStackItsRowsAndKeepTheirRoles_WhenItsBoxIsNarrowerThanStackBelow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table/stack-below");
        await page.SetViewportSizeAsync(390, 800);
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Trail conditions" });
        var title = table.GetByRole(AriaRole.Rowheader, new() { Name = "Summit Gate", Exact = true });
        var length = table.GetByRole(AriaRole.Cell, new() { Name = "11.9 km", Exact = true });

        // The row header heads the card, the cells sit under it with their labels, and the header row only hides.
        var titleBox = (await title.BoundingBoxAsync())!;
        Assert.True((await length.BoundingBoxAsync())!.Y > titleBox.Y + titleBox.Height / 2);
        Assert.Equal((await table.BoundingBoxAsync())!.Width, titleBox.Width, tolerance: 1);
        Assert.Equal("block", await length.EvaluateAsync<string>("cell => getComputedStyle(cell, '::before').display"));
        await Expect(table.GetByRole(AriaRole.Columnheader)).ToHaveCountAsync(5);
        Assert.True(await table.EvaluateAsync<double>("table => table.tHead.getBoundingClientRect().height") <= 1);
        await Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(4);
        Assert.Empty((await table.RunAxe(AxeTests.WcagAA)).Violations);
        if (browser == "chromium")
        {
            // Playwright works roles out from the markup, so Chromium's own tree shows that the layout kept them.
            var counts = await BrowserRoleCountsAsync(page, "table", "row", "columnheader", "rowheader", "cell");
            Assert.Equal([1, 4, 5, 3, 12], counts);
        }

        // A wide window with a narrow frame stacks too, and a frame wider than 640px shows the table.
        await page.SetViewportSizeAsync(1280, 800);
        await table.EvaluateAsync("table => table.closest('[style]').style.inlineSize = '400px'");
        titleBox = (await title.BoundingBoxAsync())!;
        Assert.True((await length.BoundingBoxAsync())!.Y > titleBox.Y + titleBox.Height / 2);
        await table.EvaluateAsync("table => table.closest('[style]').style.inlineSize = '700px'");
        Assert.True(await table.EvaluateAsync<double>("table => table.tHead.getBoundingClientRect().height") > 20);
        Assert.Equal((await title.BoundingBoxAsync())!.Y, (await length.BoundingBoxAsync())!.Y, tolerance: 1);
        Assert.Equal("none", await length.EvaluateAsync<string>("cell => getComputedStyle(cell, '::before').display"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldKeepItsHeaderInView_WhenItsRowsScrollWithStickyHeader(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table");
        var log = page.GetByRole(AriaRole.Region, new() { Name = "Trail log" });
        var header = log.GetByRole(AriaRole.Columnheader, new() { Name = "Trail" });

        await log.EvaluateAsync("log => log.scrollTop = log.scrollHeight");

        await Expect(log.GetByRole(AriaRole.Rowheader, new() { Name = "June 20" })).ToBeInViewportAsync();
        var area = (await log.BoundingBoxAsync())!;
        var box = (await header.BoundingBoxAsync())!;
        Assert.Equal(area.Y, box.Y, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldDrawItsGridLinesAndShadeTheHoveredRow_WhenAsked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table");
        var huts = page.GetByRole(AriaRole.Table, new() { Name = "Hut beds" });
        var row = huts.GetByRole(AriaRole.Row, new() { Name = "Summit Gate" });

        await row.HoverAsync();

        // Both: a line under each row and between columns, but none after the last column.
        await Expect(huts.GetByRole(AriaRole.Cell, new() { Name = "12" })).ToHaveCSSAsync("border-inline-end-style",
            "solid");
        await Expect(huts.GetByRole(AriaRole.Cell, new() { Name = "12" })).ToHaveCSSAsync("border-block-end-style",
            "solid");
        await Expect(huts.GetByRole(AriaRole.Cell, new() { Name = "July to mid-September" }))
            .ToHaveCSSAsync("border-inline-end-style", "none");
        Assert.NotEqual("rgba(0, 0, 0, 0)",
            await row.EvaluateAsync<string>("row => getComputedStyle(row).backgroundColor"));
        // None leaves out the rows' lines but keeps the header's.
        await huts.EvaluateAsync("table => table.classList.replace('tb-table--lines-both', 'tb-table--lines-none')");
        await Expect(huts.GetByRole(AriaRole.Cell, new() { Name = "12" })).ToHaveCSSAsync("border-block-end-style",
            "none");
        await Expect(huts.GetByRole(AriaRole.Columnheader, new() { Name = "Beds" }))
            .ToHaveCSSAsync("border-block-end-style", "solid");
        // Vertical draws the columns' lines and not the rows'.
        await huts.EvaluateAsync(
            "table => table.classList.replace('tb-table--lines-none', 'tb-table--lines-vertical')");
        await Expect(huts.GetByRole(AriaRole.Cell, new() { Name = "12" })).ToHaveCSSAsync("border-inline-end-style",
            "solid");
        await Expect(huts.GetByRole(AriaRole.Cell, new() { Name = "12" })).ToHaveCSSAsync("border-block-end-style",
            "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldShadeAStripedRowsHeaderCellWithTheRow_WhenStriped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table");
        var hours = page.GetByRole(AriaRole.Table, new() { Name = "Opening hours" });
        var striped = hours.GetByRole(AriaRole.Rowheader, new() { Name = "River valley" });
        const string Fill = "cell => getComputedStyle(cell.parentElement).backgroundColor";

        // The row is shaded, and its header cell paints nothing over that, as its other cells don't.
        Assert.NotEqual("rgba(0, 0, 0, 0)", await striped.EvaluateAsync<string>(Fill));
        foreach (var cell in new[] { striped, hours.GetByRole(AriaRole.Cell, new() { Name = "10–16" }) })
        {
            await Expect(cell).ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");
            await Expect(cell).ToHaveCSSAsync("background-image", "none");
        }

        // The stripe is the app's own color when it sets one.
        await hours.EvaluateAsync("table => table.style.setProperty('--tb-table-stripe-color', 'rgb(1, 2, 3)')");
        Assert.Equal("rgb(1, 2, 3)", await striped.EvaluateAsync<string>(Fill));
    }

    private static ILocator Link(IPage page, string name) =>
        page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldScrollAFocusedLinkClearOfTheHeader_WhenItLandsBehindIt(string browser)
    {
        var page = await OpenAsync(browser, "/table-sticky");

        foreach (var (box, name) in new[] { ("plain", "Plain 12"), ("zero", "Zero 12"), ("large", "Large 12") })
        {
            // The link starts just below the box's top, where the header covers it.
            await page.GetByTestId(box).EvaluateAsync("""
                (box, name) => {
                    const link = [...box.querySelectorAll('a')].find(candidate => candidate.textContent === name);
                    box.scrollTop += link.getBoundingClientRect().top - box.getBoundingClientRect().top - 4;
                }
                """, name);
            await Link(page, name).FocusAsync();

            var header = (await page.GetByTestId(box).GetByRole(AriaRole.Columnheader).BoundingBoxAsync())!;
            var link = (await Link(page, name).BoundingBoxAsync())!;
            Assert.True(link.Y >= header.Y + header.Height - 1,
                $"{box}: link at {link.Y}, header ends at {header.Y + header.Height}");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldLeaveAMenusItemsOutOfTheHeadersRoom_WhenARowHoldsAMenu(string browser)
    {
        var page = await OpenAsync(browser, "/table-sticky");
        var margin = (ILocator control) =>
            control.EvaluateAsync<string>("control => getComputedStyle(control).scrollMarginBlockStart");
        var actions = page.GetByRole(AriaRole.Button, new() { Name = "Actions" });
        await actions.ClickAsync();
        var item = page.GetByRole(AriaRole.Menuitem, new() { Name = "Rename" });
        await Expect(item).ToBeVisibleAsync();

        Assert.NotEqual("0px", await margin(actions));
        Assert.Equal("0px", await margin(item));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldScrollInItsAreaAndLeaveThePageAlone_WhenItIsWiderThanAPhone(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table",
            new() { ViewportSize = new() { Width = 360, Height = 640 } });
        var area = page.GetByRole(AriaRole.Region, new() { Name = "Trail details" });

        var scrolls = await area.EvaluateAsync<bool>("area => area.scrollWidth > area.clientWidth");
        var pageScrolls = await page.EvaluateAsync<bool>(
            "() => document.documentElement.scrollWidth > document.documentElement.clientWidth");

        Assert.True(scrolls);
        Assert.False(pageScrolls);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Example_ShouldShowCardsInPlaceOfTheTable_WhenTheWindowIsNarrowerThanMd(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table/cards-on-a-phone");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Trail conditions" });
        var cards = page.GetByRole(AriaRole.List, new() { Name = "Trail conditions" });
        await Expect(table).ToBeVisibleAsync();
        await Expect(cards).ToHaveCountAsync(0);

        await page.SetViewportSizeAsync(390, 800);

        await Expect(cards.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(3);
        await Expect(table).ToHaveCountAsync(0);
    }
}
