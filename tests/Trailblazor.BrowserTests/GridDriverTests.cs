using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The grid helpers that edit cells and rows, and wait for the app's save.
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
}
