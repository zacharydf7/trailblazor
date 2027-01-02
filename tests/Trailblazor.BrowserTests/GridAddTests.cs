using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridAddTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AddRowAsync_ShouldFocusTheNewRowsFirstField_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/grid-add");
        var grid = page.Tb().Grid("Hikes");

        await grid.AddRowAsync();

        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldAddTheRowAndFocusItsCell_WhenEnterIsPressedInTheNewRow(string browser)
    {
        var page = await OpenAsync(browser, "/grid-add");
        var grid = page.Tb().Grid("Hikes");
        await grid.AddRowAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();

        await page.Keyboard.TypeAsync("Fern Gully");
        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.NewRow).ToHaveCountAsync(0);
        await Expect(await grid.CellAsync("Fern Gully", "Name")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGoToTheAddedRowsPageAndFocusItsCell_WhenTheRowLandsOnAnotherPage(string browser)
    {
        var page = await OpenAsync(browser, "/grid-add?pageSize=2");
        var grid = page.Tb().Grid("Hikes");
        await grid.AddRowAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();

        await page.Keyboard.TypeAsync("Fern Gully");
        await page.Keyboard.PressAsync("Enter");

        await Expect(await grid.CellAsync("Fern Gully", "Name")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldDiscardTheNewRowAndFocusAddRow_WhenEscapeIsPressedInIt(string browser)
    {
        var page = await OpenAsync(browser, "/grid-add");
        var grid = page.Tb().Grid("Hikes");
        await grid.AddRowAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(grid.NewRow).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-part=add-row]")).ToBeFocusedAsync();
        Assert.Equal(1, await grid.RowCountAsync());
    }

    // Scrolls a virtualized grid of the page far enough down that its first row is no longer drawn.
    private static async Task<ILocator> ScrollDownAsync(IPage page, string grid)
    {
        var box = page.GetByRole(AriaRole.Grid, new() { Name = grid, Exact = true }).Locator("xpath=..");
        await box.EvaluateAsync("box => box.scrollTop = 6000");
        await Expect(box.Locator("tr[data-key='1']")).ToHaveCountAsync(0);
        return box;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AddRowAsync_ShouldKeepTheNewRowUnderTheHeader_WhenAVirtualizedGridIsScrolledDown(string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-add");
        var grid = page.Tb().Grid("Hikes");
        var box = await ScrollDownAsync(page, "Hikes");

        await grid.AddRowAsync();

        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();
        var head = (await box.Locator("thead").BoundingBoxAsync())!;
        var row = (await grid.NewRow.BoundingBoxAsync())!;
        Assert.InRange(row.Y - (head.Y + head.Height), -1, 1);
        Assert.True(await box.EvaluateAsync<double>("box => box.scrollTop") > 5000);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldScrollToTheSavedRowAndFocusIt_WhenEnterIsPressedInAVirtualizedGridsNewRow(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-add");
        var grid = page.Tb().Grid("Hikes");
        await ScrollDownAsync(page, "Hikes");
        await grid.AddRowAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();

        await page.Keyboard.TypeAsync("Fern Gully");
        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.NewRow).ToHaveCountAsync(0);
        await Expect(await grid.CellAsync("Fern Gully", "Name")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldFocusTheSavedRow_WhenItLandsFarFromTheTopOfAVirtualizedGrid(string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-add");
        var grid = page.Tb().Grid("Hikes");
        await grid.AddRowAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();

        await page.Keyboard.TypeAsync("Fern Gully");
        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.NewRow).ToHaveCountAsync(0);
        await Expect(page.Locator("tr[data-key='501'] td[data-column=Name]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveBetweenTheAddedRowAndTheRowsBelow_WhenABatchGridVirtualizes(string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-add");
        var grid = page.Tb().Grid("Trail log");
        await grid.AddRowAsync();
        await Expect(grid.NewRow.Locator("td[data-column=Name] input")).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Cedar Flats");
        await page.Keyboard.PressAsync("Enter");
        var added = grid.NewRow.Locator("td[data-column=Name]");
        await Expect(added).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(await grid.CellAsync("Entry 1", "Name")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");

        await Expect(added).ToBeFocusedAsync();
    }
}
