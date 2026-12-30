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
