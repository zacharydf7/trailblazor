using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridSpanRowsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<ILocator> OpenGridAsync(string browser, string name)
    {
        var page = await OpenAsync(browser, "/grid-span-rows");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = name, Exact = true });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid }))
            .ToHaveAttributeAsync("data-ready", "");
        return grid;
    }

    private static ILocator Cell(ILocator grid, int row, string column) =>
        grid.Locator($"tbody tr[data-key='{row}'] > td[data-column='{column}']");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKeys_ShouldMoveThroughAMergedCellAsOne_WhenItSpansRows(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails");
        var page = grid.Page;
        var north = Cell(grid, 1, "Region");
        var south = Cell(grid, 4, "Region");
        await Cell(grid, 2, "Name").ClickAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(north).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(grid, 2, "Name")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(south).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Cell(grid, 6, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(south).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(north).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(grid.Locator("thead th[data-column=Region]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKeys_ShouldLandOnTheMergedCellFromAboveAndBelow_WhenMovingIntoItsColumn(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails");
        var page = grid.Page;
        await Cell(grid, 6, "Region").ClickAsync();

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Cell(grid, 4, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(grid, 5, "Name")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 1, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(grid, 3, "Name")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldActForTheRowAMergedCellWasReachedFrom_WhenHomeEndOrSpaceIsPressed(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails");
        var page = grid.Page;
        await Cell(grid, 3, "LengthKm").ClickAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 1, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(grid.Locator("tbody tr[data-key='3']")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(grid.Locator("tbody tr[data-key='1']")).ToHaveAttributeAsync("aria-selected", "false");
        await page.Keyboard.PressAsync("End");
        await Expect(Cell(grid, 3, "LengthKm")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(grid.Locator("tbody tr[data-key='3'] [data-part=select] input")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKeys_ShouldReachTheMergedCellTowardTheReadingStart_WhenTheGridIsRightToLeft(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails right to left");
        var page = grid.Page;
        await Cell(grid, 5, "Name").ClickAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(grid, 4, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 5, "Name")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ArrowKeys_ShouldCrossEachMergedCellInTurn_WhenTwoColumnsNextToEachOtherMerge(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails by grade");
        var page = grid.Page;
        await Cell(grid, 2, "Name").ClickAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 1, "Grade")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 1, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(grid, 2, "Name")).ToBeFocusedAsync();
        await Cell(grid, 5, "Name").ClickAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 3, "Grade")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 4, "Region")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Cell(grid, 6, "Grade")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldFocusTheMergedCellThatCoversTheNextRow_WhenACoveredRowIsDeleted(string browser)
    {
        var grid = await OpenGridAsync(browser, "Deletable trails");
        var page = grid.Page;
        await Cell(grid, 2, "Name").ClickAsync();

        await page.Keyboard.PressAsync("Delete");

        await Expect(grid.Locator("tbody tr[data-key='2']")).ToHaveCountAsync(0);
        await Expect(Cell(grid, 1, "Region")).ToBeFocusedAsync();
        await Expect(Cell(grid, 1, "Region")).ToHaveAttributeAsync("rowspan", "2");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(grid, 3, "Name")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldDeleteTheMergedCellsFirstRow_WhenDeleteIsPressedOnIt(string browser)
    {
        var grid = await OpenGridAsync(browser, "Deletable trails");
        var page = grid.Page;
        await Cell(grid, 3, "Name").ClickAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 1, "Region")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Delete");

        await Expect(grid.Locator("tbody tr[data-key='1']")).ToHaveCountAsync(0);
        await Expect(grid.Locator("tbody tr[data-key='3']")).ToHaveCountAsync(1);
        await Expect(Cell(grid, 2, "Region")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldClickTheMergedCellsFirstRow_WhenEnterIsPressedOnIt(string browser)
    {
        var grid = await OpenGridAsync(browser, "Deletable trails");
        var page = grid.Page;
        var clicked = page.Locator("output[aria-label='Clicked trail']");
        await Cell(grid, 3, "Name").ClickAsync();
        await Expect(clicked).ToHaveTextAsync("Cedar Flats");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(grid, 1, "Region")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(clicked).ToHaveTextAsync("Pine Hollow");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldReadAMergedCellInEveryRowItSpans_WhenCellsMerge(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails");
        var helper = grid.Page.Tb().Grid("Trails");

        var rows = await helper.RowsAsync();

        Assert.Equal(["North", "North", "North", "South", "South", "West"], rows.Select(row => row[0]));
        Assert.Equal(["North", "Cedar Flats", "3"], rows[2]);
        await Expect(await helper.CellAsync("Cedar Flats", "Region")).ToHaveAttributeAsync("rowspan", "3");
        await Expect(await helper.CellAsync("Fern Loop", "Name")).ToHaveTextAsync("Fern Loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MergedCell_ShouldKeepTheSurface_WhenARowItSpansIsStripedOrHovered(string browser)
    {
        var grid = await OpenGridAsync(browser, "Trails");
        const string Background = "cell => getComputedStyle(cell).backgroundColor";
        var surface = await grid.Locator("thead th[data-column=Region]").EvaluateAsync<string>(Background);

        await Cell(grid, 2, "Name").HoverAsync();

        Assert.Equal(surface, await Cell(grid, 1, "Region").EvaluateAsync<string>(Background));
        Assert.NotEqual(await grid.Locator("tbody tr[data-key='1']").EvaluateAsync<string>(Background),
            await grid.Locator("tbody tr[data-key='2']").EvaluateAsync<string>(Background));
        var box = await Cell(grid, 1, "Region").BoundingBoxAsync();
        var rows = await Task.WhenAll(new[] { 1, 3 }.Select(row => grid.Locator($"tbody tr[data-key='{row}']")
            .BoundingBoxAsync()));
        Assert.Equal(rows[0]!.Y, box!.Y, 1);
        Assert.Equal(rows[1]!.Y + rows[1]!.Height, box.Y + box.Height, 1);
    }
}
