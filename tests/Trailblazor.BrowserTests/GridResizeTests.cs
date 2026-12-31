using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridResizeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<IPage> OpenResizeAsync(string browser) =>
        await ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));

    internal static async Task<IPage> ReadyAsync(IPage page)
    {
        await Expect(Grid(page)).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    internal static ILocator Table(IPage page) => page.GetByRole(AriaRole.Table, new() { Name = "Trail widths" });

    // The examples and docs pages hold other grids, whose column menus use the same button and item names.
    internal static ILocator Grid(IPage page) => page.Locator("[data-part=grid]").Filter(new() { Has = Table(page) });

    internal static ILocator Header(IPage page, string column) => Table(page).Locator($"th[data-column={column}]");

    internal static Task<double> WidthAsync(ILocator header) =>
        header.EvaluateAsync<double>("th => Math.round(th.getBoundingClientRect().width)");

    // A width the grid keeps, within a pixel, since the browser and the grid may round a half pixel apart.
    internal static Regex Near(double width, string before = "", string after = "") =>
        new($"{before}({width - 1}|{width}|{width + 1}){after}");

    private static async Task ChooseAsync(IPage page, string column, string item)
    {
        await Grid(page).Tb().Menu($"Options for {column}").ChooseAsync(item);
    }

    // Whether the text in each of the column's cells, header first, shows whole on one line: neither wrapped nor
    // cut short by a clip.
    internal static Task<bool[]> OnOneLineAsync(IPage page, string column) => Table(page)
        .Locator($"th[data-column={column}], tbody td[data-column={column}]").EvaluateAllAsync<bool[]>("""
            cells => cells.map(cell => {
                const tops = new Set();
                const walker = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT);
                while (walker.nextNode()) {
                    // The column menu is in the header, and its text still shows while it fades out.
                    if (walker.currentNode.parentElement.closest('[popover]')) {
                        continue;
                    }

                    const range = document.createRange();
                    range.selectNodeContents(walker.currentNode);
                    [...range.getClientRects()].filter(rect => rect.width > 1)
                        .forEach(rect => tops.add(Math.round(rect.top)));
                }
                const clipped = [cell, ...cell.querySelectorAll('*')].some(element =>
                    getComputedStyle(element).overflowX === 'hidden' && element.scrollWidth > element.clientWidth + 1);
                return tops.size === 1 && !clipped;
            })
            """);

    internal static async Task FitAsync(IPage page, string column)
    {
        var header = Header(page, column);
        var before = await header.GetAttributeAsync("style");
        await ChooseAsync(page, column, $"Fit {column} to its content");
        await Expect(header).Not.ToHaveAttributeAsync("style", before ?? "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldFitTheColumnToItsLongestText_WhenFitToContentIsChosen(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var surface = Header(page, "Surface");
        // At its narrowest, neither "Surface underfoot" nor the longest surface shows whole.
        for (var step = 0; step < 4; step++)
        {
            await ChooseAsync(page, "Surface", "Make Surface narrower");
        }

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync("Surface");
        var narrow = await OnOneLineAsync(page, "Surface");

        await FitAsync(page, "Surface");
        var fitted = await WidthAsync(surface);
        var whole = await OnOneLineAsync(page, "Surface");
        for (var step = 0; step < 4; step++)
        {
            await ChooseAsync(page, "Surface", "Make Surface wider");
        }

        await FitAsync(page, "Surface");

        Assert.Equal([false, true, true, false, true], narrow);
        Assert.All(whole, Assert.True);
        Assert.InRange(await WidthAsync(surface), fitted - 1, fitted + 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldLeaveARadioInTheColumnChecked_WhenFitToContentIsChosen(string browser)
    {
        // A checked radio, like a rating in a cell template, whose group a copy of it would join.
        var page = await OpenResizeAsync(browser);
        var cell = Table(page).Locator("tbody td[data-column=Surface]").First;
        await cell.EvaluateAsync("cell => cell.insertAdjacentHTML('beforeend', "
            + "'<input type=\"radio\" name=\"fit-rating\" value=\"3\" checked aria-label=\"Three\">')");

        await FitAsync(page, "Surface");

        Assert.True(await cell.Locator("input[name=fit-rating]").IsCheckedAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldWidenTheColumnAndKeepTheOthers_WhenMakeWiderIsChosen(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var name = Header(page, "Name");
        var (before, nameBefore) = (await WidthAsync(region), await WidthAsync(name));

        await ChooseAsync(page, "Region", "Make Region wider");

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync("Region");
        Assert.InRange(await WidthAsync(region), before + 30, before + 34);
        Assert.InRange(await WidthAsync(name), nameBefore - 1, nameBefore + 1);
        await Expect(Table(page)).ToHaveClassAsync(new Regex("tb-data-grid__table--fixed"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldMoveTheColumnAndKeepFocusOnItsMenu_WhenMoveLaterIsChosenWithTheKeys(
        string browser)
    {
        var page = await OpenResizeAsync(browser);
        var menu = Grid(page).GetByRole(AriaRole.Button, new() { Name = "Options for Region", Exact = true });
        await menu.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page).GetByRole(AriaRole.Menuitem, new() { Name = "Move Region earlier" }))
            .ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Column order")).ToHaveTextAsync("Name, LengthKm, Region, Surface, Notes");
        var headers = Table(page).Locator("thead th[data-column]");
        Assert.Equal(["Name", "LengthKm", "Region", "Surface", "Notes"],
            await headers.EvaluateAllAsync<string[]>("cells => cells.map(cell => cell.dataset.column)"));
        await Expect(menu).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldHideTheColumnAndFocusTheColumnsMenu_WhenHideIsChosenWithTheKeys(string browser)
    {
        var page = await OpenResizeAsync(browser);
        await HideRegionWithTheKeysAsync(page);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldFocusTheColumnsMenuAfterAHide_WhenItRunsInWebAssembly(string browser)
    {
        var page = await ReadyAsync(await OpenDocsAsync(browser, "components/data-grid"));
        await HideRegionWithTheKeysAsync(page);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chooser_ShouldKeepTheWidthsFixed_WhenAColumnHiddenBeforeTheFirstResizeIsShown(string browser)
    {
        var page = await OpenResizeAsync(browser);
        await Grid(page).Tb().Menu("Columns").ChooseAsync("Region");
        await Expect(Header(page, "Region")).ToHaveCountAsync(0);
        await ChooseAsync(page, "Name", "Make Name wider");
        await Expect(Table(page)).ToHaveClassAsync(new Regex("tb-data-grid__table--fixed"));

        await Grid(page).Tb().Menu("Columns").ChooseAsync("Region");

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync("Region");
        await Expect(Table(page)).ToHaveClassAsync(new Regex("tb-data-grid__table--fixed"));
    }

    private static async Task HideRegionWithTheKeysAsync(IPage page)
    {
        await Grid(page).GetByRole(AriaRole.Button, new() { Name = "Options for Region", Exact = true }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page).GetByRole(AriaRole.Menuitem, new() { Name = "Move Region earlier" }))
            .ToBeFocusedAsync();
        // Hide comes before the menu's sort and group items.
        await page.Keyboard.PressAsync("End");
        for (var step = 0; step < 3; step++)
        {
            await page.Keyboard.PressAsync("ArrowUp");
        }

        await Expect(Grid(page).GetByRole(AriaRole.Menuitem, new() { Name = "Hide Region" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Hidden columns")).ToHaveTextAsync("Region");
        await Expect(Header(page, "Region")).ToHaveCountAsync(0);
        await Expect(Grid(page).GetByRole(AriaRole.Button, new() { Name = "Columns", Exact = true }))
            .ToBeFocusedAsync();
    }

    // WebAssembly renders before the menu's own focus return runs, unlike a server circuit.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldKeepFocusOnTheMovedColumnsMenu_WhenItRunsInWebAssembly(string browser)
    {
        var page = await ReadyAsync(await OpenDocsAsync(browser, "components/data-grid"));
        var menu = Grid(page).GetByRole(AriaRole.Button, new() { Name = "Options for Region", Exact = true });
        await menu.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page).GetByRole(AriaRole.Menuitem, new() { Name = "Move Region earlier" }))
            .ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Column order")).ToHaveTextAsync("Name, LengthKm, Region, Surface, Notes");
        await Expect(menu).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldStopAtTheColumnsMinimum_WhenMakeNarrowerIsChosenAgain(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var output = page.GetByLabel("Column widths");

        for (var step = 0; step < 6; step++)
        {
            await ChooseAsync(page, "Name", "Make Name narrower");
        }

        await Expect(output).ToContainTextAsync("Name 160px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldGiveTheColumnsBackTheirWidths_WhenResetIsChosen(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var before = await WidthAsync(region);
        await ChooseAsync(page, "Region", "Make Region wider");
        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync("Region");

        await ChooseAsync(page, "Region", "Reset column widths");

        await Expect(page.GetByLabel("Column widths")).ToHaveTextAsync("Columns at their starting widths.");
        await Expect(Table(page)).Not.ToHaveClassAsync(new Regex("tb-data-grid__table--fixed"));
        Assert.InRange(await WidthAsync(region), before - 1, before + 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldWidenTheColumn_WhenReachedAndChosenWithTheKeys(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var before = await WidthAsync(region);
        await Grid(page).GetByRole(AriaRole.Button, new() { Name = "Options for Region", Exact = true }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page).GetByRole(AriaRole.Menuitem, new() { Name = "Move Region earlier" }))
            .ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Grid(page).GetByRole(AriaRole.Menuitem, new() { Name = "Make Region wider" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync("Region");
        Assert.InRange(await WidthAsync(region), before + 30, before + 34);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldResizeWithTheArrowsAndKeepTheWidthOnEnter_WhenAltRIsPressed(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var sort = region.GetByRole(AriaRole.Button, new() { Name = "Region", Exact = true });
        var before = await WidthAsync(region);
        await sort.FocusAsync();

        await page.Keyboard.PressAsync("Alt+KeyR");
        await Expect(region).ToHaveAttributeAsync("data-resizing", "");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("Space");
        await Expect(region).ToHaveAttributeAsync("data-width", Near(before + 80, "^", "$"));
        await Expect(page.GetByLabel("Column widths")).ToHaveTextAsync("Columns at their starting widths.");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync(Near(before + 80, "Region ", "px"));
        await Expect(region).Not.ToHaveAttributeAsync("data-resizing", "");
        await Expect(sort).ToBeFocusedAsync();
        Assert.InRange(await WidthAsync(region), before + 79, before + 81);
        Assert.Null(await region.GetAttributeAsync("aria-sort"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldGiveTheWidthBack_WhenEscapeIsPressedWhileResizingWithTheKeys(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var name = Header(page, "Name");
        var before = await WidthAsync(name);
        var menu = name.GetByRole(AriaRole.Button, new() { Name = "Options for Name" });
        await menu.FocusAsync();

        await page.Keyboard.PressAsync("Alt+KeyR");
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        // Down would open the menu whose button holds focus.
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(name).ToHaveAttributeAsync("data-width", Near(before + 64, "^", "$"));
        await Expect(menu).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(name).Not.ToHaveAttributeAsync("data-resizing", "");
        await Expect(Table(page)).Not.ToHaveClassAsync(new Regex("tb-data-grid__table--fixed"));
        Assert.InRange(await WidthAsync(name), before - 1, before + 1);
        await Expect(page.GetByLabel("Column widths")).ToHaveTextAsync("Columns at their starting widths.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldKeepTheWidth_WhenFocusLeavesTheGridWhileResizingWithTheKeys(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var before = await WidthAsync(region);
        await region.GetByRole(AriaRole.Button, new() { Name = "Region", Exact = true }).FocusAsync();

        await page.Keyboard.PressAsync("Alt+KeyR");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(region).ToHaveAttributeAsync("data-width", Near(before + 16, "^", "$"));
        await page.GetByLabel("Column widths").ClickAsync();

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync(Near(before + 16, "Region ", "px"));
        await Expect(region).Not.ToHaveAttributeAsync("data-resizing", "");
    }

    // A Russian layout types "к" on the key where others have R, and Alt+R still starts the resize.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldStartAResize_WhenAltIsPressedWithTheRKeyOfANonLatinLayout(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var sort = region.GetByRole(AriaRole.Button, new() { Name = "Region", Exact = true });

        await sort.DispatchEventAsync("keydown", new { key = "к", code = "KeyR", altKey = true, bubbles = true });

        await Expect(region).ToHaveAttributeAsync("data-resizing", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldWidenTheColumnWithLeft_WhenThePageIsRightToLeft(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, "/examples/data-grid?dir=rtl"));
        var region = Header(page, "Region");
        var before = await WidthAsync(region);
        await region.GetByRole(AriaRole.Button, new() { Name = "Region", Exact = true }).FocusAsync();

        await page.Keyboard.PressAsync("Alt+KeyR");
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync(Near(before + 16, "Region ", "px"));
        Assert.InRange(await WidthAsync(region), before + 15, before + 17);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldKeepFocusOnTheCellWhileResizing_WhenTheGridHasCellNavigation(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail effort" });
        var hours = grid.Locator("th[data-column=Hours]");
        var before = await WidthAsync(hours);
        await hours.FocusAsync();

        await page.Keyboard.PressAsync("Alt+KeyR");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(hours).ToHaveAttributeAsync("data-width", Near(before + 16, "^", "$"));
        await Expect(hours).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(hours).Not.ToHaveAttributeAsync("data-resizing", "");
        await Expect(hours).Not.ToBeFocusedAsync();
        Assert.InRange(await WidthAsync(hours), before + 15, before + 17);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldDrawItsEdgeInTheHighlightColor_WhenResizingWithTheKeysInForcedColors(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, "/examples/data-grid",
            new() { ForcedColors = ForcedColors.Active }));
        var highlight = await page.EvaluateAsync<string>(@"() => {
            const probe = document.body.appendChild(document.createElement('div'));
            probe.style.cssText = 'background: Highlight; forced-color-adjust: none';
            return getComputedStyle(probe).backgroundColor; }");
        var name = Header(page, "Name");
        await name.GetByRole(AriaRole.Button, new() { Name = "Options for Name" }).FocusAsync();

        await page.Keyboard.PressAsync("Alt+KeyR");

        await Expect(name).ToHaveAttributeAsync("data-resizing", "");
        Assert.Contains(highlight, await name.Locator("[data-part=resize]")
            .EvaluateAsync<string>("edge => getComputedStyle(edge).backgroundImage"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ColumnMenu_ShouldStartAResizeWithTheKeys_WhenResizeIsChosen(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var before = await WidthAsync(region);

        await ChooseAsync(page, "Region", "Resize Region");
        await Expect(region).ToHaveAttributeAsync("data-resizing", "");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync(Near(before + 16, "Region ", "px"));
        await Expect(region.GetByRole(AriaRole.Button, new() { Name = "Options for Region" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeColumnWithKeysAsync_ShouldStepTheWidthAndWaitForIt_WhenCalled(string browser)
    {
        var page = await OpenResizeAsync(browser);
        var region = Header(page, "Region");
        var before = await WidthAsync(region);

        await page.Tb().Grid("Trail widths").ResizeColumnWithKeysAsync("Region", 3);
        var widened = double.Parse((await region.GetAttributeAsync("data-width"))!);
        await page.Tb().Grid("Trail widths").ResizeColumnWithKeysAsync("Region", -2);

        Assert.InRange(widened, before + 47, before + 49);
        Assert.InRange(double.Parse((await region.GetAttributeAsync("data-width"))!), before + 15, before + 17);
    }
}

// Dragging uses pointer capture, which Firefox can leak into parallel pages, so it runs with the other drag tests.
[Collection(nameof(PointerDrags))]
public class GridResizeDragTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldResizeTheColumn_WhenItsHeadersEdgeIsDragged(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var name = GridResizeTests.Header(page, "Name");
        var region = GridResizeTests.Header(page, "Region");
        var (before, regionBefore) = (await GridResizeTests.WidthAsync(name), await GridResizeTests.WidthAsync(region));
        await name.ScrollIntoViewIfNeededAsync();
        var edge = (await name.Locator("[data-part=resize]").BoundingBoxAsync())!;
        var (x, y) = (edge.X + edge.Width / 2, edge.Y + edge.Height / 2);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 60, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(page.GetByLabel("Column widths")).ToContainTextAsync("Name");
        Assert.InRange(await GridResizeTests.WidthAsync(name), before + 58, before + 62);
        Assert.InRange(await GridResizeTests.WidthAsync(region), regionBefore - 1, regionBefore + 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldKeepTheKeysWidthAndLetTheDragTakeOver_WhenTheEdgeIsDraggedWhileResizingWithTheKeys(
        string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var region = GridResizeTests.Header(page, "Region");
        var before = await GridResizeTests.WidthAsync(region);
        await region.GetByRole(AriaRole.Button, new() { Name = "Region", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("Alt+KeyR");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(region).ToHaveAttributeAsync("data-width", GridResizeTests.Near(before + 16, "^", "$"));
        await region.ScrollIntoViewIfNeededAsync();
        var edge = (await region.Locator("[data-part=resize]").BoundingBoxAsync())!;
        var (x, y) = (edge.X + edge.Width / 2, edge.Y + edge.Height / 2);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 40, y, new() { Steps = 5 });
        await page.Mouse.UpAsync();

        await Expect(region).Not.ToHaveAttributeAsync("data-resizing", "");
        await Expect(page.GetByLabel("Column widths"))
            .ToContainTextAsync(GridResizeTests.Near(before + 56, "Region ", "px"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeColumnAsync_ShouldDragTheEdgeAndWaitForTheWidth_WhenCalled(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var region = GridResizeTests.Header(page, "Region");
        var before = await GridResizeTests.WidthAsync(region);

        await page.Tb().Grid("Trail widths").ResizeColumnAsync("Region", before + 40);

        Assert.InRange(double.Parse((await region.GetAttributeAsync("data-width"))!), before + 38, before + 42);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldFitTheColumnToItsLongestText_WhenItsHeadersEdgeIsDoubleClicked(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var grid = page.Tb().Grid("Trail widths");
        await grid.ResizeColumnAsync("Surface", 600);

        await grid.FitColumnAsync("Surface");

        var fitted = await GridResizeTests.WidthAsync(GridResizeTests.Header(page, "Surface"));
        Assert.All(await GridResizeTests.OnOneLineAsync(page, "Surface"), Assert.True);
        // As the column menu's item does, which measures the same text.
        await GridResizeTests.Grid(page).Tb().Menu("Options for Surface").ChooseAsync("Make Surface wider");
        await GridResizeTests.FitAsync(page, "Surface");
        var fittedByMenu = await GridResizeTests.WidthAsync(GridResizeTests.Header(page, "Surface"));
        Assert.InRange(fittedByMenu, fitted - 1, fitted + 1);
        Assert.InRange(fitted, 128, 599);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldLeaveTheWidthsAlone_WhenAHeadersEdgeIsPressedWithoutADrag(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var name = GridResizeTests.Header(page, "Name");

        await name.Locator("[data-part=resize]").ClickAsync();
        // The helper sees that the column is as wide as asked, and drags nothing.
        await page.Tb().Grid("Trail widths").ResizeColumnAsync("Name", (await name.BoundingBoxAsync())!.Width);

        Assert.Equal("", await name.EvaluateAsync<string>("header => header.style.width"));
        await Expect(GridResizeTests.Table(page)).Not.ToHaveClassAsync(new Regex("tb-data-grid__table--fixed"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeColumnAsync_ShouldSayWhy_WhenTheColumnOptsOut(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Grid("Trail widths").ResizeColumnAsync("Notes", 200));

        Assert.Contains("leave the column's Resizable on", error.Message);
    }

    // Length (km) has a title, and Surface a custom header; both have filter menus.
    [Theory]
    [MemberData(nameof(FilterableColumns))]
    public async Task ColumnMenu_ShouldStayInReach_WhenAFilterableColumnIsAtItsMinimum(string browser, string key,
        string heading)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var header = GridResizeTests.Header(page, key);
        await page.Tb().Grid("Trail widths").ResizeColumnAsync(heading, 20);
        await Expect(header).ToHaveAttributeAsync("data-width", "128");
        var grid = GridResizeTests.Grid(page);
        var menu = grid.GetByRole(AriaRole.Button, new() { Name = $"Options for {heading}", Exact = true });
        Assert.True(await header.EvaluateAsync<bool>("(header, button) => button.getBoundingClientRect().right"
            + " <= header.getBoundingClientRect().right", await menu.ElementHandleAsync()));

        await menu.ClickAsync();
        await grid.GetByRole(AriaRole.Menuitem, new() { Name = $"Make {heading} wider" }).ClickAsync();

        await Expect(header).ToHaveAttributeAsync("data-width", "160");
    }

    public static TheoryData<string, string, string> FilterableColumns()
    {
        var columns = new TheoryData<string, string, string>();
        foreach (var browser in AllBrowsers.Names)
        {
            columns.Add(browser, "LengthKm", "Length (km)");
            columns.Add(browser, "Surface", "Surface");
        }

        return columns;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldMoveTheColumn_WhenItsHeaderIsDraggedPastAnother(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var name = GridResizeTests.Header(page, "Name");
        var region = GridResizeTests.Header(page, "Region");
        await name.ScrollIntoViewIfNeededAsync();
        var from = (await name.BoundingBoxAsync())!;
        var past = (await region.BoundingBoxAsync())!;
        var y = from.Y + from.Height / 2;

        await page.Mouse.MoveAsync(from.X + 12, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(past.X + past.Width * 0.75f, y, new() { Steps = 8 });
        await page.Mouse.UpAsync();

        await Expect(page.GetByLabel("Column order")).ToHaveTextAsync("Region, Name, LengthKm, Surface, Notes");
        Assert.Equal(["Region", "Name"], (await page.Tb().Grid("Trail widths").ColumnsAsync()).Take(2));
    }

    // Region is sortable and Notes is pinned at the end, so the drag must neither sort Region nor cross into the pinned
    // side.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldMoveWithoutSortingAndStayOffThePinnedSide_WhenASortableHeaderIsDragged(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var region = GridResizeTests.Header(page, "Region");
        var notes = GridResizeTests.Header(page, "Notes");
        await region.ScrollIntoViewIfNeededAsync();
        var from = (await region.Locator("[data-part=sort]").BoundingBoxAsync())!;
        var past = (await notes.BoundingBoxAsync())!;
        var y = from.Y + from.Height / 2;

        await page.Mouse.MoveAsync(from.X + 8, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(past.X + past.Width * 0.75f, y, new() { Steps = 8 });
        await page.Mouse.UpAsync();

        await Expect(page.GetByLabel("Column order")).ToHaveTextAsync("Name, LengthKm, Surface, Region, Notes");
        await Expect(region).Not.ToHaveAttributeAsync("aria-sort", new System.Text.RegularExpressions.Regex("."));
        await region.Locator("[data-part=sort]").ClickAsync();
        await Expect(region).ToHaveAttributeAsync("aria-sort", "ascending");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldLeaveTheColumnsWhereTheyAre_WhenEscapeIsPressedDuringAHeaderDrag(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var name = GridResizeTests.Header(page, "Name");
        await name.ScrollIntoViewIfNeededAsync();
        var from = (await name.BoundingBoxAsync())!;
        var past = (await GridResizeTests.Header(page, "Region").BoundingBoxAsync())!;
        var y = from.Y + from.Height / 2;

        await page.Mouse.MoveAsync(from.X + 12, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(past.X + past.Width * 0.75f, y, new() { Steps = 8 });
        await Expect(name).ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();

        await Expect(name).Not.ToHaveAttributeAsync("data-moving", "");
        await Expect(page.GetByLabel("Column order")).ToHaveTextAsync("Columns in their starting order.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldSortAndLeaveTheColumnsWhereTheyAre_WhenAFingerRestsOnAHeaderBeforeLifting(
        string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));
        var region = GridResizeTests.Header(page, "Region");

        Assert.True(await SlowTapAsync(region.Locator("[data-part=sort]"), "th", "data-moving"));
        // The tap sorted the column, as a tap does, and dropped it nowhere.
        await Expect(region).ToHaveAttributeAsync("aria-sort", "ascending");
        await Expect(region).Not.ToHaveAttributeAsync("data-moving", "");
        await Expect(page.GetByLabel("Column order")).ToHaveTextAsync("Columns in their starting order.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldStopAtTheColumnsMinimum_WhenItsEdgeIsDraggedPastIt(string browser)
    {
        var page = await GridResizeTests.ReadyAsync(await OpenAsync(browser, "/examples/data-grid"));

        await page.Tb().Grid("Trail widths").ResizeColumnAsync("Name", 20);

        await Expect(GridResizeTests.Header(page, "Name")).ToHaveAttributeAsync("data-width", "160");
    }
}
