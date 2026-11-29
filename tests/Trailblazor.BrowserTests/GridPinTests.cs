using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridPinTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldKeepAColumnInViewWhileTheRowsScroll_WhenItIsPinnedFromTheMenu(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Trail log" });
        var grid = page.Locator("[data-part=grid]").Filter(new() { Has = table });
        await Expect(grid).ToHaveAttributeAsync("data-ready", "");

        await grid.Tb().Menu("Options for Region").ChooseAsync("Pin Region to the start");
        // The selection column, Name, then Region.
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-2"));
        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollLeft = box.scrollWidth");

        var name = (await table.Locator("tbody td[data-column=Name]").First.BoundingBoxAsync())!;
        var region = (await table.Locator("tbody td[data-column=Region]").First.BoundingBoxAsync())!;
        Assert.Equal(name.X + name.Width, region.X, 0.5);
        await Expect(table.Locator("th[data-column=Region]")).ToHaveAttributeAsync("data-pinned", "start");
    }
}
