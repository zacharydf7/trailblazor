using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The grid helpers that edit cells and rows and wait for the app's save, and that find rows by a column's cell, by key
// and far down a virtualized grid.
public class GridDriverTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditCellAsync_ShouldReturnAfterTheAppsSave_WhenOnCellEditIsSlow(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var huts = page.Tb().Grid("Huts");

        await huts.EditCellAsync("Fjord hut", "Beds", cell => cell.NumberField("Beds").EnterAsync("10"));

        // Read at once, without Expect's retries, since the helper waited for the save.
        Assert.Equal("Saved Beds of Fjord hut", await page.GetByTestId("cell-saved").TextContentAsync());
        await Expect(await huts.CellAsync("Fjord hut", "Beds")).ToHaveTextAsync("10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CancelCellEditAsync_ShouldLeaveTheValue_WhenItsFieldWasFilled(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var huts = page.Tb().Grid("Huts");

        await huts.CancelCellEditAsync("Moss hut", "Name", cell => cell.TextField("Name").EnterAsync("Moss cabin"));

        await Expect(await huts.CellAsync("Moss hut", "Name")).ToHaveTextAsync("Moss hut");
        Assert.Equal("", await page.GetByTestId("cell-saved").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditRowAsync_ShouldSaveEveryFieldAndReturnAfterTheAppsSave_WhenSaved(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");

        var edit = await page.Tb().Grid("Hut rows").EditRowAsync("Moss hut");
        await edit.Tb().TextField("Name").EnterAsync("Moss cabin");
        await edit.Tb().NumberField("Beds").EnterAsync("6");
        await edit.SaveAsync();

        Assert.Equal("Saved Moss cabin with 6 beds", await page.GetByTestId("row-saved").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditRowAsync_ShouldSaveTheFormAndReturnAfterTheAppsSave_WhenTheGridEditsInAForm(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");

        var edit = await page.Tb().Grid("Hut forms").EditRowAsync("Fjord hut");
        await edit.Tb().NumberField("Beds").EnterAsync("12");
        await edit.SaveAsync();

        Assert.Equal("Saved Fjord hut with 12 beds", await page.GetByTestId("row-saved").TextContentAsync());
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditRowAsync_ShouldLeaveTheRow_WhenCanceled(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var rows = page.Tb().Grid("Hut rows");

        var edit = await rows.EditRowAsync("Fjord hut");
        await edit.Tb().TextField("Name").EnterAsync("Fjord cabin");
        await edit.CancelAsync();

        Assert.Equal(["Fjord hut", "8"], (await rows.RowsAsync())[0]);
        Assert.Equal("", await page.GetByTestId("row-saved").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditCellAsync_ShouldEditTheRowEachMatchFinds_WhenRowsShareTheirCities(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var legs = page.Tb().Grid("Legs");

        await legs.EditCellAsync(GridRowMatch.Cell("To", "Oslo"), "From",
            cell => cell.TextField("From").EnterAsync("Bodø"));
        await legs.EditCellAsync(GridRowMatch.Key("3"), "From", cell => cell.TextField("From").EnterAsync("Narvik"));

        Assert.Equal([["Oslo", "Bergen"], ["Bodø", "Oslo"], ["Narvik", "Tromsø"]], await legs.RowsAsync());
        await Expect(legs.Row("To", "Tromsø")).ToHaveAttributeAsync("data-key", "3");
        await Expect(legs.RowByKey("2").Locator("td").First).ToHaveTextAsync("Bodø");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => legs.CellAsync("Oslo", "To"));
        Assert.Equal("2 rows have a cell that reads \"Oslo\"; match it by a column's cell or by its key.",
            error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditCellAsync_ShouldFindAndEditARowFarDown_WhenTheGridIsVirtualized(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var route = page.Tb().Grid("Long route");

        await route.EditCellAsync("Stop 5000", "To", cell => cell.TextField("To").EnterAsync("Bergen"));

        Assert.Equal("Saved To of leg 5000", await page.GetByTestId("leg-saved").TextContentAsync());
        await Expect(await route.CellAsync(GridRowMatch.Key("5000"), "To")).ToHaveTextAsync("Bergen");

        // A row above the rows drawn is found from the top again.
        await route.EditCellAsync("Stop 10", "To", cell => cell.TextField("To").EnterAsync("Narvik"));
        Assert.Equal("Saved To of leg 10", await page.GetByTestId("leg-saved").TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectCellsAsync_ShouldThrow_WhenAVirtualizedGridCantDrawBothRowsTogether(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Tb().Grid("Long route cells")
            .SelectCellsAsync("Stop 1", "From", "Stop 300", "To"));

        Assert.Contains("can't draw the rows", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditCellAsync_ShouldFindAndEditARowFarDown_WhenAVirtualizedGridHoldsRowsBeingAdded(string browser)
    {
        var page = await OpenAsync(browser, "/grid-driver");
        var batch = page.Tb().Grid("Long batch");
        await batch.AddRowAsync();

        await batch.EditCellAsync("Stop 900", "To", cell => cell.TextField("To").EnterAsync("Bergen"));

        var cell = await batch.CellAsync(GridRowMatch.Key("900"), "To");
        await Expect(cell).ToHaveTextAsync("Bergen");
        await Expect(cell).ToHaveAttributeAsync("data-changed", "");
        await Expect(batch.NewRow).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandDetailsAsync_ShouldOpenTheRowsDetails_WhenTheRowsHaveThem(string browser)
    {
        var page = await OpenAsync(browser, "/nested-grid");
        var trails = page.Tb().Grid("Trails");
        Assert.False(await trails.IsShowingDetailsAsync("Cedar Flats"));

        await trails.ExpandDetailsAsync("Cedar Flats");
        await trails.ExpandDetailsAsync("Cedar Flats");

        Assert.True(await trails.IsShowingDetailsAsync("Cedar Flats"));
        Assert.False(await trails.IsShowingDetailsAsync("Pine Hollow"));
        var details = await trails.DetailsAsync("Cedar Flats");
        Assert.Equal([["Cedar Flats", "North", "1"], ["River path", "North", "2"]],
            await details.Tb().Grid("Stages of Cedar Flats").RowsAsync());

        await trails.CollapseDetailsAsync("Cedar Flats");

        var closed = await Assert.ThrowsAsync<InvalidOperationException>(() => trails.DetailsAsync("Cedar Flats"));
        Assert.Contains("are closed; open them with ExpandDetailsAsync.", closed.Message);
        var child = await Assert.ThrowsAsync<InvalidOperationException>(() => trails.ExpandAsync("Cedar Flats"));
        Assert.Contains("has details rather than child rows; use ExpandDetailsAsync", child.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldReadAndDriveOnlyItself_WhenARowsDetailsHoldAGridLikeIt(string browser)
    {
        var page = await OpenAsync(browser, "/nested-grid");
        var trails = page.Tb().Grid("Trails");
        await trails.ExpandDetailsAsync("Cedar Flats");
        var stages = page.Tb().Grid("Stages of Cedar Flats");
        await stages.SortAsync("Name", descending: true);
        await stages.Element.Locator("th[data-title=Km] [data-part=sort]").ClickAsync(new()
        {
            Modifiers = [KeyboardModifier.Shift],
        });
        await Expect(stages.Element.Locator("[data-part=sort-order]")).ToHaveCountAsync(2);

        Assert.Equal(["Name", "Region", "Km"], await trails.ColumnsAsync());
        Assert.Equal("Sum 60", await trails.TotalAsync("Km"));
        Assert.Equal("Sum 6", await stages.TotalAsync("Km"));
        Assert.Equal(["Sum 50"], await trails.GroupTotalsAsync("Km"));
        Assert.Equal(["Sum 3"], await stages.GroupTotalsAsync("Km"));
        await Expect(trails.Row("Cedar Flats")).ToHaveCountAsync(1);

        await trails.SortAsync("Km", descending: true);
        Assert.Equal([["Cedar Flats", "North", "30"], ["Pine Hollow", "North", "20"]], await trails.RowsAsync());

        await (await stages.EditRowAsync("River path")).CancelAsync();
        await trails.EditCellAsync("Cedar Flats", "Km", cell => cell.NumberField("Km").EnterAsync("31"));
        await Expect(await trails.CellAsync("Cedar Flats", "Km")).ToHaveTextAsync("31");
        await Expect(await stages.CellAsync("Cedar Flats", "Km")).ToHaveTextAsync("1");

        await trails.GoToPageAsync(2);
        Assert.Equal([["Eagle Ridge", "South", "10"]], await trails.RowsAsync());
        await trails.FilterAsync("Name", "Pine");
        Assert.Equal([["Pine Hollow", "North", "20"]], await trails.RowsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GoToPageAsync_ShouldTurnItsOwnPage_WhenANestedGridHasNoNameEither(string browser)
    {
        var page = await OpenAsync(browser, "/nested-grid");
        var trails = page.Tb().Grid(page.GetByTestId("unnamed").GetByRole(AriaRole.Grid).First);
        await trails.ExpandDetailsAsync("Cedar Flats");

        await trails.GoToPageAsync(2);

        Assert.Equal([["Eagle Ridge", "South", "10"]], await trails.RowsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandAsync_ShouldOpenATreeGridsRow_WhenTheRowHasDetailsToo(string browser)
    {
        var page = await OpenAsync(browser, "/nested-grid");
        var tree = page.Tb().Grid("Trail tree");

        await tree.ExpandAsync("Cedar Flats");
        await tree.ExpandDetailsAsync("River path");

        await Expect(await tree.DetailsAsync("River path")).ToHaveTextAsync("2 km");
        await tree.CollapseAsync(GridRowMatch.Key("Cedar Flats, 30"));
        Assert.Equal(3, await tree.RowCountAsync());
    }
}
