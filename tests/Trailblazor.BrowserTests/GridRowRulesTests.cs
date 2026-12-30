using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Rows of a data grid the user can't select, edit or delete. In the example, Eagle Ridge's invoice is posted.
public class GridRowRulesTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldLeaveTheRowAsItIs_WhenItsRulesReturnFalse(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/row-rules");
        var grid = page.Tb().Grid("Campsite invoices");
        Assert.False(await grid.IsSelectableAsync("Eagle Ridge"));
        Assert.False(await grid.IsEditableAsync("Eagle Ridge", "Nights"));
        Assert.False(await grid.IsDeletableAsync("Eagle Ridge"));
        var ridge = await grid.CellAsync("Eagle Ridge", "Nights");
        await ridge.ClickAsync();

        foreach (var key in new[] { "Space", "Delete", "F2" })
        {
            await page.Keyboard.PressAsync(key);
            await Expect(ridge).ToBeFocusedAsync();
        }

        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await Expect(grid.Element.Locator("tr[data-selected]")).ToHaveCountAsync(3);
        await Expect(ridge).ToBeVisibleAsync();
        await Expect(page.Locator("[data-part=editor]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectAllAsync_ShouldWaitForTheRows_WhenTheGridIsStillLoading(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/select-matching");

        await page.Tb().Grid("Hikes to review").SelectAllAsync();

        await Expect(page.GetByLabel("Selected hikes")).ToHaveTextAsync("40 matching hikes selected.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tab_ShouldOpenTheNextRowThatCanBeEdited_WhenARowBetweenCannot(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/row-rules");
        var grid = page.Tb().Grid("Campsite invoices");
        await Expect(grid.Element).ToHaveAttributeAsync("data-ready", "");
        await (await grid.CellAsync("Pine Hollow", "Nights")).ClickAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(page.Locator("[data-part=editor] input")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect((await grid.CellAsync("Cedar Flats", "Nights")).Locator("[data-part=editor] input"))
            .ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Delete_ShouldGiveFocusToTheTable_WhenNoRowLeftCanBeDeleted(string browser)
    {
        var page = await OpenAsync(browser, "/grid-row-rules");
        await Expect(page.Locator("[data-part=grid][data-ready]")).ToHaveCountAsync(1);

        await page.GetByRole(AriaRole.Button, new() { Name = "Delete Pine Hollow" }).PressAsync("Enter");

        await Expect(page.Locator("tr[data-part=row]")).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Table, new() { Name = "Trails" })).ToBeFocusedAsync();
    }
}
