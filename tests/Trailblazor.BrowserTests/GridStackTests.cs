using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridStackTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldStackItsRowsAndKeepTheirRoles_WhenNarrowerThanStackBelow(string browser)
    {
        var page = await OpenStackedAsync(browser);
        var table = page.GetByRole(AriaRole.Grid, new() { Name = "Hut stays" });
        var grid = page.Tb().Grid("Hut stays");
        var name = await grid.CellAsync("Summit Gate", "Name");
        var opens = await grid.CellAsync("Summit Gate", "Opens");

        // The row's cells wrap onto lines of the card, each with its column's heading, and the headers wrap above.
        var nameBox = (await name.BoundingBoxAsync())!;
        Assert.True((await opens.BoundingBoxAsync())!.Y > nameBox.Y + nameBox.Height);
        Assert.Equal("block", await opens.EvaluateAsync<string>("cell => getComputedStyle(cell, '::before').display"));
        Assert.Equal("static", await name.EvaluateAsync<string>("cell => getComputedStyle(cell).position"));
        var region = table.GetByRole(AriaRole.Columnheader, new() { Name = "Region" });
        Assert.True((await region.BoundingBoxAsync())!.Y < (await table.GetByRole(AriaRole.Row).Nth(1)
            .BoundingBoxAsync())!.Y);
        // A dragged row's drop line runs along the card rather than along each of its cells.
        await name.EvaluateAsync("cell => cell.parentElement.dataset.drop = 'after'");
        Assert.NotEqual("none",
            await name.EvaluateAsync<string>("cell => getComputedStyle(cell.parentElement).boxShadow"));
        Assert.Equal("none", await name.EvaluateAsync<string>("cell => getComputedStyle(cell).boxShadow"));
        await name.EvaluateAsync("cell => cell.parentElement.dataset.dropRefused = ''");
        await Expect(name.Locator("xpath=parent::tr")).ToHaveCSSAsync("border-block-start-style", "dashed");
        // Grid lines between columns don't cut through a card.
        await page.Locator("[data-part=grid]").EvaluateAsync("grid => grid.classList.add('tb-data-grid--lines-both')");
        await Expect(name).ToHaveCSSAsync("border-inline-end-width", "0px");
        await Expect(table.GetByRole(AriaRole.Row)).ToHaveCountAsync(4);
        await Expect(table.GetByRole(AriaRole.Gridcell)).ToHaveCountAsync(18);
        Assert.Empty((await table.RunAxe(AxeTests.WcagAA)).Violations);
        if (browser == "chromium")
        {
            // Playwright works roles out from the markup, so Chromium's own tree shows that the layout kept them.
            var counts = await BrowserRoleCountsAsync(page, "grid", "row", "columnheader", "gridcell");
            Assert.Equal([1, 4, 6, 18], counts);
        }

        // A wide window with a narrow frame stacks too, and a frame wider than 640px shows the table.
        await page.SetViewportSizeAsync(1280, 800);
        await SetFrameWidthAsync(page, "400px");
        nameBox = (await name.BoundingBoxAsync())!;
        Assert.True((await opens.BoundingBoxAsync())!.Y > nameBox.Y + nameBox.Height);
        await SetFrameWidthAsync(page, "700px");
        Assert.Equal((await name.BoundingBoxAsync())!.Y, (await opens.BoundingBoxAsync())!.Y, tolerance: 1);
        Assert.Equal("sticky", await name.EvaluateAsync<string>("cell => getComputedStyle(cell).position"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldSortSelectMoveByKeysEditAndOpenMenus_WhenItsRowsAreStacked(string browser)
    {
        var page = await OpenStackedAsync(browser);
        var grid = page.Tb().Grid("Hut stays");

        await page.Locator("[data-part=grid]").Tb().Menu("Options for Region").ChooseAsync("Pin Region to the start");
        // Pinning hands focus back to the column's menu button, so wait for it before moving focus elsewhere.
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Options for Region" })).ToBeFocusedAsync();
        await grid.SortAsync("Beds", descending: true);
        await grid.SelectAsync("Lake camp");
        await (await grid.CellAsync("Pine Hollow", "Name")).FocusAsync();
        foreach (var key in new[] { "ArrowRight", "ArrowRight", "ArrowRight", "ArrowRight", "ArrowDown" })
        {
            await page.Keyboard.PressAsync(key);
        }

        await Expect(page.Locator("th[data-column=Region]")).ToHaveAttributeAsync("data-pinned", "start");
        Assert.Equal(["Pine Hollow", "Lake camp", "Summit Gate"], (await grid.RowsAsync()).Select(row => row[0]));
        Assert.Equal([["Lake camp", "River valley", "24", "18", "June 1"]], await grid.SelectedAsync());
        await Expect(await grid.CellAsync("Lake camp", "Opens")).ToBeFocusedAsync();
        // Back to Booked, which Enter edits.
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Spinbutton)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ControlOrMeta+A");
        await page.Keyboard.TypeAsync("20");
        await page.Keyboard.PressAsync("Enter");
        var booked = await grid.CellAsync("Lake camp", "Booked");
        await Expect(booked).ToHaveTextAsync("20");
    }

    private async Task<IPage> OpenStackedAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/stack-below");
        await page.SetViewportSizeAsync(390, 900);
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private static Task SetFrameWidthAsync(IPage page, string width) => page.Locator("[data-part=grid]")
        .EvaluateAsync("(grid, width) => grid.parentElement.style.inlineSize = width", width);
}
