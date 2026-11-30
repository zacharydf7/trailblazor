using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Ctrl+Z, Ctrl+Y and Ctrl+D in a grid that edits in batches, and a paste into a grid that edits a cell at a time.
public class GridUndoTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldUndoAndRedoTheChange_WhenPressedOnACell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var price = page.Locator("[aria-label=Gear] tr[data-key='1'] td[data-column=Price]");
        await page.Tb().Grid("Gear").EditCellAsync("Tent", "Price", cell => cell.NumberField("Price").EnterAsync("120"));
        await Expect(price).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(price).ToHaveTextAsync("100");
        await Expect(CountOf(page)).ToHaveTextAsync("Unsaved changes: 0");
        await page.Keyboard.PressAsync("ControlOrMeta+y");
        await Expect(price).ToHaveTextAsync("120");
        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(price).ToHaveTextAsync("100");
        await page.Keyboard.PressAsync("ControlOrMeta+Shift+z");

        await Expect(price).ToHaveTextAsync("120");
        await Expect(CountOf(page)).ToHaveTextAsync("Unsaved changes: 1");
        await Expect(price).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldLeaveTheBatchAlone_WhenCtrlZIsPressedInACellsOpenField(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Tb().Grid("Gear").EditCellAsync("Stove", "Price", cell => cell.NumberField("Price").EnterAsync("45"));
        var name = page.Locator("[aria-label=Gear] tr[data-key='1'] td[data-column=Name]");
        await name.FocusAsync();
        await page.Keyboard.PressAsync("F2");
        var field = name.Locator("input");
        await Expect(field).ToBeFocusedAsync();
        await field.PressSequentiallyAsync("ly");

        await page.Keyboard.PressAsync("ControlOrMeta+z");
        await Expect(field).ToHaveValueAsync("Tent");
        await page.Keyboard.PressAsync("Escape");

        await Expect(name).ToBeFocusedAsync();
        await Expect(page.Locator("[aria-label=Gear] tr[data-key='2'] td[data-column=Price]")).ToHaveTextAsync("45");
        await Expect(CountOf(page)).ToHaveTextAsync("Unsaved changes: 1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldFillTheRangeDown_WhenCtrlDIsPressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Lantern", "Price");

        await page.Keyboard.PressAsync("ControlOrMeta+d");

        await grid.ExpectRowsAsync(["Tent", "100"], ["Stove", "100"], ["Lantern", "100"]);
        await Expect(CountOf(page)).ToHaveTextAsync("Unsaved changes: 2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldFillDownUndoAndRedo_WhenCalled(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Stove", "Price");

        await grid.FillDownAsync();
        await grid.UndoAsync();
        await grid.ExpectRowsAsync(["Tent", "100"], ["Stove", "40"], ["Lantern", "25"]);
        await grid.RedoAsync();

        await grid.ExpectRowsAsync(["Tent", "100"], ["Stove", "100"], ["Lantern", "25"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldThrow_WhenACellsEditIsOpen(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Stove", "Price");
        var name = page.Locator("[aria-label=Gear] tr[data-key='1'] td[data-column=Name]");
        await name.FocusAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(name.Locator("input")).ToBeFocusedAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(grid.UndoAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(grid.RedoAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(grid.FillDownAsync);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PasteAsync_ShouldSaveTheCellThroughOnCellEdit_WhenTheGridEditsACellAtATime(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Grid("Prices").PasteAsync("Stove", "Price", "45");

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Saved", Exact = true }))
            .ToHaveTextAsync("Stove Price 45");
        var price = page.Locator("[aria-label=Prices] tr[data-key='2'] td[data-column=Price]");
        await Expect(price).ToHaveTextAsync("45");
        await Expect(price).ToBeFocusedAsync();
    }

    // Only Chromium lets a test write the clipboard without a click, and a real Ctrl+V reads it.
    [Theory]
    [InlineData("chromium")]
    public async Task Keys_ShouldPasteTheClipboardIntoTheCell_WhenCtrlVIsPressedInAGridThatEditsACellAtATime(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-undo", new() { Permissions = ["clipboard-read", "clipboard-write"] });
        await Expect(page.Locator("[data-part=grid]").Last).ToHaveAttributeAsync("data-ready", "");
        await page.EvaluateAsync("() => navigator.clipboard.writeText('Tent 2')");
        var name = page.Locator("[aria-label=Prices] tr[data-key='1'] td[data-column=Name]");
        await name.FocusAsync();

        await page.Keyboard.PressAsync("ControlOrMeta+V");

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Saved", Exact = true }))
            .ToHaveTextAsync("Tent Name Tent 2");
        await Expect(name).ToBeFocusedAsync();
    }

    private static ILocator CountOf(IPage page) => page.Locator("[data-part=change-count]");

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/grid-undo");
        foreach (var grid in await page.Locator("[data-part=grid]").AllAsync())
        {
            await Expect(grid).ToHaveAttributeAsync("data-ready", "");
        }

        return page;
    }
}
