using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class GridCellsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGrowAndClearTheRange_WhenShiftAndTheArrowsArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await (await grid.CellAsync("Pine Hollow", "Name")).FocusAsync();

        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await page.Keyboard.PressAsync("Shift+ArrowDown");

        await Expect(await grid.CellAsync("Eagle Ridge", "Region")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(await grid.CellAsync("Eagle Ridge", "Region")).ToBeFocusedAsync();
        Assert.Equal([["Pine Hollow", "North ridge"], ["Eagle Ridge", "North ridge"]], await grid.SelectedCellsAsync());
        await Expect(page.Locator("tr[aria-selected=true]")).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("td[aria-selected=true]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGrowTheRangeToTheLastRowsLastCell_WhenControlShiftEndIsPressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await (await grid.CellAsync("Pine Hollow", "Name")).FocusAsync();

        await page.Keyboard.PressAsync("ControlOrMeta+Shift+End");

        await Expect(await grid.CellAsync("Lake \"Blue\"", "Length (km)")).ToBeFocusedAsync();
        Assert.Equal([["Pine Hollow", "North ridge", "6"], ["Eagle Ridge", "North ridge", "14"],
            ["Lake \"Blue\"", "River valley", "3"]], await RangeAsync(page, grid));
    }

    // The focus ring and the range's outline sit in the same place, so focus has to change the outline's shape.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeCell_ShouldDoubleItsOutline_WhenFocusedWithColorsForced(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cells", new() { ForcedColors = ForcedColors.Active });
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        var grid = page.Tb().Grid("Hikes");
        await (await grid.CellAsync("Pine Hollow", "Name")).FocusAsync();

        await page.Keyboard.PressAsync("Shift+ArrowDown");

        var cell = await grid.CellAsync("Eagle Ridge", "Name");
        await Expect(cell).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(cell).ToBeFocusedAsync();
        await Expect(cell).ToHaveCSSAsync("outline-style", "double");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Arrow_ShouldClearTheRange_WhenPressedWithoutShift(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await grid.SelectCellsAsync("Pine Hollow", "Name", "Eagle Ridge", "Region");

        await page.Keyboard.PressAsync("ArrowDown");

        await Expect(page.Locator("td[aria-selected=true]")).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        Assert.Equal([["River valley", "3"]], await RangeAsync(page, grid));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CopyAsync_ShouldCopyTheRangeAsTextAndATable_WhenCtrlCIsPressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await grid.SelectCellsAsync("Eagle Ridge", "Name", "Lake \"Blue\"", "Length (km)");
        await page.EvaluateAsync("""
            () => addEventListener('copy', event => window.copiedHtml = event.clipboardData.getData('text/html'),
                { once: true })
            """);

        var text = await grid.CopyAsync();

        Assert.Equal("Eagle Ridge\tNorth ridge\t14\r\n\"Lake \"\"Blue\"\"\"\tRiver valley\t3", text);
        Assert.Equal("<table><tr><td>Eagle Ridge</td><td>North ridge</td><td>14</td></tr>"
            + "<tr><td>Lake &quot;Blue&quot;</td><td>River valley</td><td>3</td></tr></table>",
            await page.EvaluateAsync<string>("() => window.copiedHtml"));
        await Expect(await grid.CellAsync("Lake \"Blue\"", "Length (km)")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CopyAsync_ShouldCopyTheCellInFocus_WhenNoRangeIsSelected(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await (await grid.CellAsync("Eagle Ridge", "Region")).FocusAsync();

        Assert.Equal("North ridge", await grid.CopyAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldSelectTheCellsCrossedWithoutClickingTheRow_WhenThePointerMovesAcrossThem(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        var from = await (await grid.CellAsync("Pine Hollow", "Name")).BoundingBoxAsync();
        var to = await (await grid.CellAsync("Pine Hollow", "Length (km)")).BoundingBoxAsync();

        await page.Mouse.MoveAsync(from!.X + 5, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to!.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 8 });
        await page.Mouse.UpAsync();

        var length = await grid.CellAsync("Pine Hollow", "Length (km)");
        await Expect(length).ToBeFocusedAsync();
        await Expect(length).ToHaveAttributeAsync("aria-selected", "true");
        Assert.Equal([["Pine Hollow", "North ridge", "6"]], await grid.SelectedCellsAsync());
        Assert.Equal("", await page.EvaluateAsync<string>("() => getSelection().toString()"));
        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Row clicks", Exact = true })).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ShiftClick_ShouldSelectCellsButNotRows_WhenTheGridSelectsBoth(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var clicks = page.GetByRole(AriaRole.Status, new() { Name = "Row clicks", Exact = true });

        await page.Tb().Grid("Hikes").SelectCellsAsync("Pine Hollow", "Name", "Eagle Ridge", "Region");

        await Expect(clicks).ToHaveTextAsync("1");
        await Expect(page.Locator("tr[aria-selected=true]")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldClickTheRow_WhenPressedAfterADrag(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        var from = await (await grid.CellAsync("Pine Hollow", "Name")).BoundingBoxAsync();
        var to = await (await grid.CellAsync("Pine Hollow", "Region")).BoundingBoxAsync();
        await page.Mouse.MoveAsync(from!.X + 5, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to!.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 8 });
        await page.Mouse.UpAsync();
        await Expect(await grid.CellAsync("Pine Hollow", "Region")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Row clicks", Exact = true })).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldStartANewRange_WhenTheFirstRowOfTheOldOneIsGone(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await grid.SelectCellsAsync("Pine Hollow", "Name", "Eagle Ridge", "Name");
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove the first hike" }).ClickAsync();
        await Expect(page.Locator("td[aria-selected=true]")).ToHaveCountAsync(0);
        await (await grid.CellAsync("Eagle Ridge", "Name")).FocusAsync();

        await page.Keyboard.PressAsync("Shift+ArrowDown");

        await Expect(page.Locator("td[aria-selected=true]")).ToHaveCountAsync(2);
        Assert.Equal([["Eagle Ridge"], ["Lake \"Blue\""]], await grid.SelectedCellsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldStartANewRange_WhenTheFirstColumnOfTheOldOneIsHidden(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Hikes");
        await grid.SelectCellsAsync("Pine Hollow", "Region", "Eagle Ridge", "Length (km)");
        await page.Tb().Menu("Columns").ChooseAsync("Region");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("td[aria-selected=true]")).ToHaveCountAsync(0);
        await (await grid.CellAsync("Eagle Ridge", "Name")).FocusAsync();

        await page.Keyboard.PressAsync("Shift+ArrowRight");

        await Expect(page.Locator("td[aria-selected=true]")).ToHaveCountAsync(2);
        Assert.Equal([["Eagle Ridge", "14"]], await grid.SelectedCellsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEditor_ShouldShowItsWholeTextAndButton_WhenADateOrTimeColumnHasNoWidth(string browser)
    {
        var page = await OpenAsync(browser, "/grid-editor-width");
        var cells = page.GetByRole(AriaRole.Grid, new() { Name = "Hikes" }).Locator("tbody tr[data-part=row] > td");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");

        for (var index = 0; index < 4; index++)
        {
            var cell = cells.Nth(index);
            var width = (await cell.BoundingBoxAsync())!.Width;
            await cell.DblClickAsync();
            await Expect(cell.Locator(".tb-data-grid__editor input").First).ToBeFocusedAsync();

            foreach (var box in await cell.Locator(".tb-data-grid__editor input").AllAsync())
            {
                Assert.True(await ShowsWholeValueAsync(box), $"{await box.InputValueAsync()} is cut off.");
            }

            Assert.True(await cell.EvaluateAsync<bool>(ButtonInsideScript));
            Assert.InRange((await cell.BoundingBoxAsync())!.Width - width, -0.5, 0.5);
            await page.Keyboard.PressAsync("Escape");
            await Expect(cell.Locator(".tb-data-grid__editor")).ToHaveCountAsync(0);
        }
    }

    // Whether an open editor's button ends inside its cell.
    private const string ButtonInsideScript = """
        cell => cell.querySelector('.tb-data-grid__editor :is([data-part=toggle], [aria-haspopup])')
            .getBoundingClientRect().right <= cell.getBoundingClientRect().right
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Header_ShouldEndItsTitleWithAnEllipsis_WhenItsSetWidthIsNarrowerThanTheTitle(string browser)
    {
        var page = await OpenAsync(browser, "/grid-narrow-headers");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.GetByRole(AriaRole.Columnheader)).ToHaveCountAsync(2);

        foreach (var header in await page.GetByRole(AriaRole.Columnheader).AllAsync())
        {
            // The title's own box is cut short and ends inside the header, so the ellipsis it ends with shows.
            Assert.True(await header.EvaluateAsync<bool>("""
                header => {
                    const title = header.querySelector('.tb-data-grid__sort > span:first-child, .tb-data-grid__title');
                    const end = header.getBoundingClientRect().right - parseFloat(getComputedStyle(header).paddingRight);
                    const style = getComputedStyle(title);
                    return style.textOverflow === 'ellipsis' && title.scrollWidth > title.clientWidth
                        && title.getBoundingClientRect().right - parseFloat(style.paddingRight) <= end + 0.5;
                }
                """), $"{await header.TextContentAsync()} is cut mid-letter.");
        }
    }

    // The selected range, once the server has marked it.
    private static async Task<IReadOnlyList<IReadOnlyList<string>>> RangeAsync(IPage page, TbGridLocator grid)
    {
        await Expect(page.Locator("td[aria-selected=true]").First).ToBeVisibleAsync();
        return await grid.SelectedCellsAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditableCell_ShouldShowATextCursorAndAnOutlineUnderThePointer_WhenItCanStartAnEdit(string browser)
    {
        var page = await OpenAsync(browser, "/grid-editable-hint");
        var name = page.Locator("tr[data-key='1'] td[data-column=Name]");
        var length = page.Locator("tr[data-key='1'] td[data-column=LengthKm]");
        var strong = await SystemColorAsync(page, "var(--tb-border-strong)");

        await name.HoverAsync();
        await Expect(name).ToHaveCSSAsync("cursor", "text");
        await Expect(name).ToHaveCSSAsync("outline-style", "solid");
        await Expect(name).ToHaveCSSAsync("outline-color", strong);

        await length.HoverAsync();
        await Expect(name).ToHaveCSSAsync("outline-style", "none");
        await Expect(length).ToHaveCSSAsync("cursor", "auto");
        await Expect(length).ToHaveCSSAsync("outline-style", "none");

        // An open editor has its own border, so its cell leaves the outline off.
        await name.DblClickAsync();
        await Expect(name.Locator("input")).ToBeFocusedAsync();
        await name.HoverAsync();
        await Expect(name).ToHaveCSSAsync("outline-style", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditableCell_ShouldKeepTheTextCursorAndItsOwnOutline_WhenItIsFocusedInARangeOrChanged(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-editable-hint");
        var strong = await SystemColorAsync(page, "var(--tb-border-strong)");
        var ring = await SystemColorAsync(page, "var(--tb-focus-ring-color)");
        var name = page.Locator("tr[data-key='2'] td[data-column=Name]");
        var opened = page.Locator("tr[data-key='2'] td[data-column=Opened]");

        // A cell the keys reach shows the focus ring, not the outline.
        await page.Locator("tr[data-key='2'] td[data-column=LengthKm]").ClickAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(opened).ToBeFocusedAsync();
        await opened.HoverAsync();
        await Expect(opened).ToHaveCSSAsync("cursor", "text");
        await Expect(opened).ToHaveCSSAsync("outline-color", ring);

        // Cells in a range keep the range's outline.
        await page.Keyboard.PressAsync("Shift+ArrowLeft");
        await Expect(page.Locator("td.tb-data-grid__cell--in-range")).ToHaveCountAsync(2);
        foreach (var cell in new[] { name, opened })
        {
            await cell.HoverAsync();
            await Expect(cell).Not.ToHaveCSSAsync("outline-color", strong);
        }

        // A changed cell keeps its own mark, and the cursor still says it can be edited again.
        var changed = page.Locator("tr[data-key='1'] td[data-column=Name]");
        await changed.DblClickAsync();
        await changed.Locator("input").FillAsync("Pine loop");
        await changed.Locator("input").PressAsync("Enter");
        await Expect(changed).ToHaveAttributeAsync("data-changed", "");
        await page.Locator("tr[data-key='1'] td[data-column=LengthKm]").ClickAsync();
        await changed.HoverAsync();
        await Expect(changed).ToHaveCSSAsync("cursor", "text");
        await Expect(changed).ToHaveCSSAsync("outline-style", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EditableCell_ShouldKeepItsOutlineInASystemColor_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/grid-editable-hint", new() { ForcedColors = ForcedColors.Active });
        var name = page.Locator("tr[data-key='1'] td[data-column=Name]");

        await name.HoverAsync();

        await Expect(name).ToHaveCSSAsync("outline-style", "solid");
        await Expect(name).ToHaveCSSAsync("outline-color", await SystemColorAsync(page, "CanvasText"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SmallGrid_ShouldLeaveAGapAboveAndBelowItsContent_WhenComfortableOrCompact(string browser)
    {
        var page = await OpenAsync(browser, "/grid-small-controls");

        foreach (var density in new[] { "comfortable", "compact" })
        {
            await page.Locator("html").EvaluateAsync("(html, density) => html.dataset.tbDensity = density", density);
            // A number field's steppers make it 26px tall, 2px more than a plain small field.
            foreach (var (cell, control) in new[]
            {
                ("tr[data-key='1'] td[data-column=actions]", "button"),
                ("tr[data-key='1'] td[data-column=note]", "[data-part=control]"),
                ("tr[data-key='1'] td[data-column=hikers]", "[data-part=control]"),
                ("[aria-label=Huts] td[data-column=actions]", "button"),
                ("tr[data-key='2'] td[data-column=status]", "[data-lines]"),
                ("[aria-label=Huts] td[data-column=status]", "[data-lines]"),
            })
            {
                var gaps = await page.Locator(cell).EvaluateAsync<double[]>(
                    "(cell, control) => { const box = cell.getBoundingClientRect(); "
                    + "const inner = cell.querySelector(control).getBoundingClientRect(); "
                    + "return [inner.top - box.top, box.bottom - inner.bottom, inner.height]; }", control);
                Assert.True(gaps[..2].All(gap => gap >= 1), $"{cell} at {density}: {string.Join(", ", gaps)}");
                // WCAG 2.5.8 asks for a 24px target, which a compact small cell would shrink a control below.
                Assert.True(gaps[2] >= 23.5, $"{cell} at {density} is {gaps[2]}px tall");
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SmallGrid_ShouldKeepThePageSizeForAControlInARowsDetailsOrAPopover_WhenComfortableOrCompact(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-small-controls");

        foreach (var density in new[] { "comfortable", "compact" })
        {
            await page.Locator("html").EvaluateAsync("(html, density) => html.dataset.tbDensity = density", density);
            var expected = (await page.GetByTestId("reference").BoundingBoxAsync())!.Height;
            await page.GetByRole(AriaRole.Button, new() { Name = "Gear" }).ClickAsync();
            await Expect(page.GetByTestId("popover-button")).ToBeVisibleAsync();

            Assert.Equal(expected, (await page.GetByTestId("detail-button").BoundingBoxAsync())!.Height, 0.5);
            Assert.Equal(expected, (await page.GetByTestId("popover-button").BoundingBoxAsync())!.Height, 0.5);
            await page.Keyboard.PressAsync("Escape");
            await Expect(page.GetByTestId("popover-button")).ToBeHiddenAsync();
        }
    }

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/grid-cells");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        return page;
    }
}
