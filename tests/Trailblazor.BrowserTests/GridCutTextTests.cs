using Microsoft.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// A column's MaxLines cuts its text off, and the whole text shows in a tooltip made for the cell the pointer or focus
// is on.
public class GridCutTextTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string LongName = "Pine Hollow by way of the old mill and the lake";

    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cell_ShouldShowItsWholeTextInATooltipAndTakeItAway_WhenHoveredAndLeft(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trails", Exact = true });
        var name = Text(grid, "Name", 0);
        Assert.True(await name.EvaluateAsync<bool>("text => text.scrollWidth > text.clientWidth"));

        await name.HoverAsync();
        await Expect(name.Locator("[data-part=tooltip]")).ToBeVisibleAsync();
        await Expect(name.Locator("[data-part=tooltip]")).ToHaveTextAsync(LongName);
        await Text(grid, "Name", 1).HoverAsync();

        await Expect(grid.Locator("[data-part=tooltip]")).ToHaveCountAsync(0);
        await Expect(name).ToHaveTextAsync(LongName);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cell_ShouldShowItsWholeTextInATooltip_WhenFocusedWithTheArrows(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trails", Exact = true });
        await page.Tb().ReadyAsync(page.Tb().Grid("Trails").Element);
        await grid.Locator("tbody td").First.ClickAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Text(grid, "Name", 0).Locator("[data-part=tooltip]")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Text(grid, "Note", 0).Locator("[data-part=tooltip]")).ToBeVisibleAsync();
        await Expect(grid.Locator("[data-part=tooltip]")).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");

        await Expect(grid.Locator("[data-part=tooltip]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cell_ShouldShowItsTooltipWithoutAnError_WhenAClosingPopupGivesItFocusBack(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trails", Exact = true });
        await page.Tb().ReadyAsync(page.Tb().Grid("Trails").Element);
        await grid.Locator("tbody td").First.ClickAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        var tooltip = Text(grid, "Name", 0).Locator("[data-part=tooltip]");
        await Expect(tooltip).ToBeVisibleAsync();

        // The browser hands focus back while it's still hiding the popup, and no other popover can show until it's
        // done.
        await page.EvaluateAsync("""
            () => {
                const popup = document.createElement('div');
                popup.popover = 'auto';
                popup.innerHTML = '<button autofocus>Close to the lake</button>';
                document.body.append(popup);
                popup.showPopover();
            }
            """);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Close to the lake" })).ToBeFocusedAsync();
        await Expect(tooltip).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Escape");

        await Expect(tooltip).ToBeVisibleAsync();
        Assert.Empty(errors);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CutOffText_ShouldTakeTabAndShowItsTooltip_WhenTheGridHasNoCellNavigation(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Trails to hike" });
        await Expect(Text(table, "Name", 0)).ToHaveAttributeAsync("tabindex", "0");

        await page.GetByRole(AriaRole.Button, new() { Name = "Rename the first trail" }).FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(Text(table, "Name", 0)).ToBeFocusedAsync();
        await Expect(Text(table, "Name", 0)).ToHaveCSSAsync("outline-style", "solid");
        await Expect(Text(table, "Name", 0).Locator("[data-part=tooltip]")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(table.Locator("[data-part=tooltip]")).ToHaveCountAsync(0);
        await Expect(table.Locator("[data-part=cell-text][tabindex]")).ToHaveCountAsync(1);
        await Expect(page.Locator(":is([role=grid], [role=treegrid]) > tbody > [data-part=row] [data-part=cell-text][tabindex]"))
            .ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CutOffText_ShouldGiveUpItsTabStop_WhenItFitsOrTheGridGetsCellNavigation(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var table = page.Locator("table[aria-label='Trails to hike']");
        var stops = table.Locator("[data-part=cell-text][tabindex]");
        await Expect(stops).ToHaveCountAsync(1);

        await table.Locator("thead th").First.EvaluateAsync("header => header.style.width = '28rem'");
        await Expect(stops).ToHaveCountAsync(0);
        await table.Locator("thead th").First.EvaluateAsync("header => header.style.width = '10rem'");
        await Expect(stops).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Select cells to hike" }).PressAsync("Enter");
        await Expect(stops).ToHaveCountAsync(0);

        await table.Locator("tbody td").First.ClickAsync();
        await Expect(table.Locator("tbody td").First).ToBeFocusedAsync();
        await Expect(table.Locator("tbody [tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CutOffText_ShouldKeepItsTabStopsInStep_WhenRowsAreDrawnAndTextsChange(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var table = page.Locator("table[aria-label='Every trail']");
        var far = table.Locator("[data-part=cell-text]", new() { HasText = "Trail 250" });
        await Expect(table.Locator("[data-part=cell-text][tabindex]").First).ToBeVisibleAsync();
        await Expect(far).ToHaveCountAsync(0);

        await table.Locator("xpath=ancestor::*[@data-part='scroll'][1]")
            .EvaluateAsync("box => box.scrollTop = box.scrollHeight / 2");
        await Expect(far).ToHaveAttributeAsync("tabindex", "0");
        await page.GetByRole(AriaRole.Button, new() { Name = "Shorten every name" }).PressAsync("Enter");

        await Expect(far).ToHaveTextAsync("Trail 250");
        await Expect(table.Locator("[data-part=cell-text][tabindex]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CutOffText_ShouldTakeFocus_WhenEnterMovesIntoARowsDetails(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trails with spurs" });
        await grid.Locator("[data-part=detail-toggle]").First.ClickAsync();
        var text = page.GetByRole(AriaRole.Table, new() { Name = "Spurs" }).Locator("[data-part=cell-text]");
        await Expect(text).ToHaveAttributeAsync("tabindex", "0");

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(text).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldShowTheNewText_WhenTheTextChangesUnderIt(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var name = Text(page.GetByRole(AriaRole.Table, new() { Name = "Trails to hike" }), "Name", 0);
        await name.HoverAsync();
        await Expect(name.Locator("[data-part=tooltip]")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Rename the first trail" }).PressAsync("Enter");

        await Expect(name.Locator("[data-part=tooltip]"))
            .ToHaveTextAsync("Pine Hollow by way of the new bridge and the lake");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cell_ShouldCopyAndReadItsTextOnce_WhenItsTooltipShows(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var grid = page.Tb().Grid("Trails");
        await page.Tb().ReadyAsync(grid.Element);
        await grid.Row("Trail", LongName).Locator("td").First.ClickAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(grid.Element.Locator("[data-part=tooltip]")).ToBeVisibleAsync();

        Assert.Equal(LongName, await grid.CopyAsync());
        Assert.Equal(LongName, (await grid.RowsAsync())[0][1]);
        await Expect(grid.Row(LongName)).ToHaveCountAsync(1);
        await Expect(grid.Row("Trail", LongName)).ToHaveCountAsync(1);
        await grid.ClickRowAsync(LongName);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldStayAway_WhenAPressSelectsCells(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trails", Exact = true });
        await Text(grid, "Name", 0).HoverAsync();
        await Expect(grid.Locator("[data-part=tooltip]")).ToBeVisibleAsync();

        await page.Mouse.DownAsync();
        await Expect(grid.Locator("[data-part=tooltip]")).ToHaveCountAsync(0);
        var note = (await Text(grid, "Note", 0).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(note.X + note.Width / 2, note.Y + note.Height / 2, new() { Steps = 8 });

        await Expect(grid.Locator("td[data-in-range]")).ToHaveCountAsync(2);
        await page.WaitForTimeoutAsync(400);
        Assert.Equal(0, await grid.Locator("[data-part=tooltip]").CountAsync());
    }

    // Playwright can't hold a finger down in every browser, so the page's own events stand in for one.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cell_ShouldShowItsTooltipForAHeldFinger_WhenTheTapIsTheCells(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        var name = Text(page.GetByRole(AriaRole.Grid, new() { Name = "Trails", Exact = true }), "Name", 0);

        await name.EvaluateAsync("""
            async text => {
                for (const type of ['pointerover', 'pointerdown']) {
                    text.dispatchEvent(new PointerEvent(type, { pointerType: 'touch', bubbles: true }));
                    await null;
                }
            }
            """);
        await Expect(name.Locator("[data-part=tooltip]")).ToHaveCountAsync(0);

        await Expect(name.Locator("[data-part=tooltip]")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeCell_ShouldKeepItsTextBesideItsButton_WhenCutOff(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cut-text");
        foreach (var (name, column) in new[] { ("Trails and spurs", "Name"), ("Notes and spurs", "Note") })
        {
            var grid = page.GetByRole(AriaRole.Treegrid, new() { Name = name });
            var toggle = grid.Locator("[data-part=tree-toggle]").First;
            var text = Text(grid, column, 0);
            var (button, box) = ((await toggle.BoundingBoxAsync())!, (await text.BoundingBoxAsync())!);
            var line = await text.EvaluateAsync<float>("text => parseFloat(getComputedStyle(text).lineHeight)");

            Assert.True(box.X >= button.X + button.Width, $"{name}: text at {box.X}, button to {button.X + button.Width}");
            Assert.Equal(button.Y + button.Height / 2, box.Y + line / 2, tolerance: 1.5f);

            // The button takes the cell's focus.
            await toggle.FocusAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            await page.Keyboard.PressAsync("ArrowUp");
            await Expect(toggle).ToBeFocusedAsync();
            await Expect(text.Locator("[data-part=tooltip]")).ToBeVisibleAsync();
        }
    }

    private static ILocator Text(ILocator grid, string column, int row) =>
        grid.Locator($"tbody td[data-column={column}] [data-part=cell-text]").Nth(row);
}
