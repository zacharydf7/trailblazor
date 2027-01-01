using Deque.AxeCore.Playwright;
using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DataGridTests(BrowserFixture fixture) : DataGridKeysTests(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldDrawItsGridLinesAndKeepTheDropLine_WhenAsked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.Locator("[data-part=grid]").Filter(new() { Has = page.GetByRole(AriaRole.Table,
            new() { Name = "Hut bookings", Exact = true }) });
        var beds = grid.GetByRole(AriaRole.Cell, new() { Name = "24", Exact = true });
        var lastRow = grid.Locator("tbody tr.tb-data-grid__row").Last;

        await Expect(beds).ToHaveCSSAsync("border-inline-end-style", "solid");
        await Expect(beds).ToHaveCSSAsync("border-block-end-style", "solid");
        await grid.EvaluateAsync(
            "grid => grid.classList.replace('tb-data-grid--lines-both', 'tb-data-grid--lines-none')");
        await Expect(beds).ToHaveCSSAsync("border-inline-end-style", "none");
        await Expect(beds).ToHaveCSSAsync("border-block-end-style", "none");
        await Expect(grid.GetByRole(AriaRole.Columnheader).First).ToHaveCSSAsync("border-block-end-style", "solid");
        await grid.EvaluateAsync(
            "grid => grid.classList.replace('tb-data-grid--lines-none', 'tb-data-grid--lines-vertical')");
        await Expect(beds).ToHaveCSSAsync("border-inline-end-style", "solid");
        await Expect(beds).ToHaveCSSAsync("border-block-end-style", "none");

        // A refused drop after the last row draws its line on the edge the grid lines leave out.
        await lastRow.EvaluateAsync("row => { row.dataset.drop = 'after'; row.dataset.dropRefused = ''; }");

        await Expect(lastRow.Locator("td").First).ToHaveCSSAsync("border-block-end-style", "dashed");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectionFollowsFocus_ShouldSelectTheRowFocusComesInto_WhenAFieldIsClickedOrTabbedInto(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/focus-select");
        var grid = page.Tb().Grid("Bookings");

        await page.GetByRole(AriaRole.Textbox, new() { Name = "Note for Cedar Flats" }).ClickAsync();
        await page.Keyboard.TypeAsync("Bring water");

        await Expect(grid.Row("Cedar Flats")).ToHaveAttributeAsync("data-selected", "");
        await Expect(Readout(page, "Selected booking")).ToHaveTextAsync("Selected: Cedar Flats.");
        await page.Keyboard.PressAsync("Tab");
        await Expect(grid.Row("Summit Gate")).ToHaveAttributeAsync("data-selected", "");
        await Expect(grid.Row("Cedar Flats")).Not.ToHaveAttributeAsync("data-selected", "");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Note for Cedar Flats" }))
            .ToHaveValueAsync("Bring water");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Links_ShouldSortAndPageTheGrid_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-grid-links");
        var names = page.Locator("tbody td");
        await Expect(names).ToHaveTextAsync(["Pine Hollow", "Cedar Flats"]);

        await page.GetByRole(AriaRole.Link, new() { Name = "Name" }).ClickAsync();
        await Expect(names).ToHaveTextAsync(["Aspen Loop", "Cedar Flats"]);
        await page.GetByRole(AriaRole.Link, new() { Name = "Page 2" }).ClickAsync();

        await Expect(names).ToHaveTextAsync(["Eagle Ridge", "Pine Hollow"]);
        Assert.Contains("sort=name", page.Url);
        Assert.Contains("page=2", page.Url);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldBeClicked_WhenThePointerSlipsWhileClickingItsSelectedText(string browser)
    {
        var page = await OpenRowsAsync(browser);
        var cell = RowCell(page, "Ridge loop");
        await cell.DblClickAsync(new() { Position = OnTheText });
        Assert.NotEqual("", await page.EvaluateAsync<string>("() => document.getSelection().toString()"));
        var box = (await cell.BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(box.X + OnTheText.X, box.Y + OnTheText.Y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + OnTheText.X + 1, box.Y + OnTheText.Y);
        await page.Mouse.UpAsync();

        await Expect(Readout(page, "Row clicks")).ToHaveTextAsync("Ridge loop, Ridge loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldBeClicked_WhenItsSelectedTextIsClicked(string browser)
    {
        var page = await OpenRowsAsync(browser);
        var cell = RowCell(page, "Ridge loop");
        await cell.DblClickAsync(new() { Position = OnTheText });
        Assert.NotEqual("", await page.EvaluateAsync<string>("() => document.getSelection().toString()"));

        await cell.ClickAsync(new() { Position = OnTheText });

        await Expect(Readout(page, "Row clicks")).ToHaveTextAsync("Ridge loop, Ridge loop");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldBeClickedOnce_WhenDoubleClicked(string browser)
    {
        var page = await OpenRowsAsync(browser);

        await RowCell(page, "Ridge loop").DblClickAsync();
        await RowCell(page, "Creek path").ClickAsync();

        await Expect(Readout(page, "Row clicks")).ToHaveTextAsync("Ridge loop, Creek path");
        await Expect(Readout(page, "Selected")).ToHaveTextAsync("Ridge loop, Creek path");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Row_ShouldNotBeClicked_WhenADragSelectsItsText(string browser)
    {
        var page = await OpenRowsAsync(browser);
        var box = (await RowCell(page, "Ridge loop").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(box.X + 12, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + 50, box.Y + box.Height / 2, new() { Steps = 4 });
        await page.Mouse.UpAsync();
        Assert.NotEqual("", await page.EvaluateAsync<string>("() => document.getSelection().toString()"));
        await RowCell(page, "Creek path").ClickAsync();

        await Expect(Readout(page, "Row clicks")).ToHaveTextAsync("Creek path");
        await Expect(Readout(page, "Selected")).ToHaveTextAsync("Creek path");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Focus_ShouldStayOnThePage_WhenAVirtualizedGridDropsTheFocusedRowAsItScrolls(string browser)
    {
        var page = await OpenAsync(browser, "/grid-keys");
        await Expect(page.Locator("[data-part=grid]").First).ToHaveAttributeAsync("data-ready", "");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Many numbers" });
        var cell = grid.GetByRole(AriaRole.Gridcell, new() { Name = "1", Exact = true });
        await cell.FocusAsync();

        await ScrollBox(page, "Many numbers").EvaluateAsync("box => box.scrollTop = box.scrollHeight");

        await Expect(cell).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body"));

        await ScrollBox(page, "Many numbers").EvaluateAsync("box => box.scrollTop = 0");
        await Expect(cell).ToHaveCountAsync(1);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Focus_ShouldStayOnThePage_WhenARowIsRemovedAfterFocusLeftTheGrid(string browser)
    {
        var page = await OpenRowsAsync(browser);
        await RowCell(page, "Ridge loop").FocusAsync();
        await page.GetByText("Elsewhere").ClickAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Remove the first row" }).ClickAsync();

        await Expect(RowCell(page, "Ridge loop")).ToHaveCountAsync(0);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement === document.body"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldSortByOneColumnAlone_WhenAskedWhileSortedByTwo(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var trails = page.Tb().Grid("Trails");
        await trails.SortAsync("Region");
        await Table(page, "Trails").Locator("th[data-title=Name] [data-part=sort]")
            .ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(Table(page, "Trails").Locator(".tb-data-grid__sort-order")).ToHaveCountAsync(2);

        await trails.SortAsync("Region", descending: true);

        await Expect(Table(page, "Trails").Locator(".tb-data-grid__sort-order")).ToHaveCountAsync(0);
        await Expect(Table(page, "Trails").Locator("th[data-title=Region]")).ToHaveAttributeAsync("aria-sort",
            "descending");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldSelectByBoxRowAndHeaderButNotByACellsButton_WhenEachIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var trails = page.Tb().Grid("Trails");
        var chosen = Readout(page, "Chosen and planned");

        await trails.SelectAsync("Cedar Flats");
        await (await trails.CellAsync("Fern Gully", "Region")).ClickAsync();
        await Expect(chosen).ToContainTextAsync("Chosen: Cedar Flats, Fern Gully.");
        await page.GetByRole(AriaRole.Button, new() { Name = "Plan Pine Hollow loop" }).ClickAsync();
        await Expect(chosen).ToContainTextAsync("Planning Pine Hollow loop.");
        await Expect(chosen).ToContainTextAsync("Chosen: Cedar Flats, Fern Gully.");
        var all = Table(page, "Trails").GetByRole(AriaRole.Checkbox, new() { Name = "Select all rows" });
        Assert.True(await all.EvaluateAsync<bool>("box => box.indeterminate"));
        await all.CheckAsync();

        await Expect(Table(page, "Trails").Locator("tr[data-part=row][data-selected]")).ToHaveCountAsync(5);
        Assert.False(await all.EvaluateAsync<bool>("box => box.indeterminate"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldLoadEachSortedPageFromTheProvider_WhenSortedPagedAndAClickedRowIsChosen(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var log = page.Tb().Grid("Hike log");
        var hours = Table(page, "Hike log").Locator("tbody td[data-column=Hours]");
        await Expect(hours).ToHaveCountAsync(4);

        // Read once, without retrying, so the helpers must have waited for the provider's rows.
        await log.SortAsync("Hours", descending: true);
        Assert.Equal(["7.0", "7.0", "7.0", "5.5"], await hours.AllTextContentsAsync());
        await log.GoToPageAsync(2);
        Assert.Equal("5.5", await hours.First.TextContentAsync());
        Assert.Equal(2, await log.PageAsync());
        Assert.StartsWith("5–", await log.RangeTextAsync());
        await (await log.CellAsync("Lake camp", "Hours")).ClickAsync();

        await Expect(log.Row("Lake camp")).ToHaveAttributeAsync("data-selected", "");
        await Expect(Readout(page, "Chosen hike")).ToContainTextAsync("chosen");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldAlignEachCellAsItsColumnSays_WhenShown(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var table = Table(page, "Trails");

        await Expect(table.Locator("thead th[data-column=LengthKm]")).ToHaveCSSAsync("text-align", "end");
        await Expect(table.Locator("tbody td[data-column=LengthKm]").First).ToHaveCSSAsync("text-align", "end");
        await Expect(table.Locator("tbody td[data-column=Name]").First).ToHaveCSSAsync("text-align", "start");
        await Expect(table.Locator("tbody td[data-part=select]").First).ToHaveCSSAsync("text-align", "center");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Filters_ShouldKeepADateRangeAsNarrowAsTwoDatesNeed_WhenTheGridIsSqueezed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        await page.SetViewportSizeAsync(390, 900);
        var filter = page.Locator(".tb-data-grid__filter--date").First;
        await Expect(filter.Locator("input[placeholder]")).ToHaveCountAsync(2);

        // The cell's width, then the room each box has to spare beside its placeholder.
        var sizes = await filter.EvaluateAsync<double[]>("""
            cell => [cell.getBoundingClientRect().width, ...[...cell.querySelectorAll('input')].map(input => {
                const style = getComputedStyle(input);
                const text = document.createElement('canvas').getContext('2d');
                text.font = `${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
                return input.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)
                    - text.measureText(input.placeholder).width;
            })]
            """);

        // The field's 17rem and the cell's padding, not the width of two default text boxes.
        Assert.InRange(sizes[0], 272, 300);
        Assert.All(sizes[1..],
            spare => Assert.True(spare >= 0, $"A date box is {-spare}px short of its placeholder."));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FilterMenu_ShouldFitItsDateRangeAndButtons_WhenTheScreenIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/filter-blank",
            new() { ViewportSize = new() { Width = 390, Height = 900 } });
        await page.Tb().Switch("Filter in menus").CheckAsync();
        var grid = page.Tb().Grid("Trail repairs");
        await grid.FilterChoicesAsync("Finished", "Not blank");
        await grid.FilterChoicesAsync("Finished", "Blank");
        Assert.Equal(3, (await grid.RowsAsync()).Count);

        await page.GetByRole(AriaRole.Button, new() { Name = "Filter Finished" }).ClickAsync();
        var panel = page.Locator("[data-column=Finished] [data-part=filter-menu] [data-part=panel]").First;
        await Expect(panel.Locator("[data-part=filter-apply]")).ToBeVisibleAsync();

        Assert.Equal(0, await panel.EvaluateAsync<int>("panel => panel.scrollWidth - panel.clientWidth"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FilterDatesAsync_ShouldSetOrClearAColumnsRange_WhenItsFilterIsInTheRowOrInAMenu(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/filter-blank");
        var grid = page.Tb().Grid("Trail repairs");

        foreach (var inMenus in new[] { false, true })
        {
            if (inMenus)
            {
                await page.Tb().Switch("Filter in menus").CheckAsync();
            }

            await grid.FilterDatesAsync("Finished", new(2026, 5, 1), new(2026, 5, 31));
            Assert.Equal("Pine Hollow loop", Assert.Single(await grid.RowsAsync())[0]);

            await grid.FilterDatesAsync("Finished", new(2026, 6, 1), null);
            Assert.Equal("Fern Gully", Assert.Single(await grid.RowsAsync())[0]);

            await grid.FilterDatesAsync("Finished", null, null);
            Assert.Equal(5, (await grid.RowsAsync()).Count);
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => grid.FilterDatesAsync("Priority", null, null));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldScrollSidewaysBeforeItsTextWrapsAWordToALine_WhenItHasLittleRoom(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid",
            new() { ViewportSize = new() { Width = 390, Height = 900 } });
        var trails = page.Tb().Grid("Trails");
        await trails.WaitForRowsAsync();
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Trails", Exact = true })
            .Or(page.GetByRole(AriaRole.Grid, new() { Name = "Trails", Exact = true })).First;

        // The Name and Region columns hold text, and keep at least 8rem each.
        foreach (var column in new[] { "Name", "Region" })
        {
            var width = await table.Locator($"thead th[data-column={column}]")
                .EvaluateAsync<double>("header => header.getBoundingClientRect().width");
            Assert.True(width >= 127.5, $"{column} is {width}px wide.");
        }

        Assert.True(await ScrollBox(page, "Trails").EvaluateAsync<bool>("box => box.scrollWidth > box.clientWidth"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldFadeTheSideWithMoreColumns_WhenItScrollsWithNoScrollbarOfItsOwn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        await page.SetViewportSizeAsync(390, 900);
        var box = page.Locator(".tb-data-grid:has(.tb-data-grid__filter--date) > [data-part=scroll]").First;
        // A scrollbar that takes room shows that the grid scrolls, so the box is given none, as on a phone.
        // The test browsers hide theirs anyway, so this matters only where a test runs in a window.
        await box.EvaluateAsync("box => box.style.scrollbarWidth = 'none'");

        await Expect(box).ToHaveAttributeAsync("data-more-right", "");
        await Expect(box).Not.ToHaveAttributeAsync("data-more-left", "");
        await box.EvaluateAsync("box => box.scrollLeft = 40");
        await Expect(box).ToHaveAttributeAsync("data-more-left", "");
        Assert.StartsWith("linear-gradient(to right, rgba(0, 0, 0, 0)",
            await box.EvaluateAsync<string>("box => getComputedStyle(box).maskImage"));
        // The box is a tab stop, and a fade would cut off its focus ring, so it goes while the ring shows.
        await box.FocusAsync();
        await page.Keyboard.PressAsync("Shift");
        await Expect(box).ToHaveCSSAsync("mask-image", "none");

        // The Trail column is pinned at the start and stays in view, so its side never fades.
        var pinned = ScrollBox(page, "Trail effort");
        await pinned.EvaluateAsync("box => box.style.scrollbarWidth = 'none'");
        await Expect(pinned).ToHaveAttributeAsync("data-more-right", "");
        await pinned.EvaluateAsync("box => box.scrollLeft = box.scrollWidth");
        await Expect(pinned).Not.ToHaveAttributeAsync("data-more-right", "");
        await Expect(pinned).Not.ToHaveAttributeAsync("data-more-left", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FilterMenu_ShouldFilterByAConditionAndCheckedChoices_WhenApplied(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var camps = page.Tb().Grid("Campsites");

        await camps.FilterAsync("Sites", "At least", "16");
        await Expect(Names(page, "Campsites")).ToHaveTextAsync(["Aspen Flat", "Dune Point", "Elk Meadow"]);
        await camps.FilterChoicesAsync("Region", "River valley");

        await Expect(Names(page, "Campsites")).ToHaveTextAsync(["Dune Point"]);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filter Region, on" })).ToBeVisibleAsync();
        await Expect(Readout(page, "Camp filters"))
            .ToHaveTextAsync("Filters: Sites GreaterThanOrEqualTo 16; Region IsAnyOf River valley.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FilterMenu_ShouldShowRowsInTheRange_WhenBetweenIsApplied(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var camps = page.Tb().Grid("Campsites");

        await camps.FilterAsync("Sites", "Between", "12", "24");

        await Expect(Names(page, "Campsites")).ToHaveTextAsync(["Aspen Flat", "Cinder Hill", "Elk Meadow"]);
        await Expect(Readout(page, "Camp filters")).ToHaveTextAsync("Filters: Sites Between 12, 24.");
        await camps.FilterAsync("Sites", "At least", "16");
        await Expect(Names(page, "Campsites")).ToHaveTextAsync(["Aspen Flat", "Dune Point", "Elk Meadow"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FilterMenu_ShouldShowRowsMeetingEitherCondition_WhenASecondIsJoinedByOr(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var camps = page.Tb().Grid("Campsites");

        await camps.FilterAsync("Sites", "At most", "8", FilterJoin.Or, "At least", "40");

        await Expect(Names(page, "Campsites")).ToHaveTextAsync(["Boulder Cove", "Dune Point"]);
        await Expect(Readout(page, "Camp filters"))
            .ToHaveTextAsync("Filters: Sites LessThanOrEqualTo 8 or Sites GreaterThanOrEqualTo 40.");
        await camps.FilterAsync("Sites", "At least", "16");
        await Expect(Names(page, "Campsites")).ToHaveTextAsync(["Aspen Flat", "Dune Point", "Elk Meadow"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FilterMenu_ShouldMoveFocusToTheSecondConditionAndBack_WhenItIsAddedAndRemoved(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = Table(page, "Campsites") }))
            .ToHaveAttributeAsync("data-ready", "");
        await page.GetByRole(AriaRole.Button, new() { Name = "Filter Sites" }).ClickAsync();
        var add = page.Locator("[data-part=filter-add-condition]:visible");
        // The menu moves focus into itself as it opens, which mustn't land after the test's own focus.
        await Expect(page.Locator("[data-part=filter-condition]:visible").First.Locator("[role=combobox]"))
            .ToBeFocusedAsync();

        await add.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("[data-part=filter-condition]:visible").Nth(1).Locator("[role=combobox]"))
            .ToBeFocusedAsync();
        await page.Locator("[data-part=filter-remove-condition]:visible").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(add).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedColumns_ShouldStayAtTheirSidesOverTheOtherCells_WhenTheRowsScrollSideways(string browser)
    {
        var page = await OpenAsync(browser, "/pinned-grid");
        var table = Table(page, "Numbers");
        var scroll = table.Locator("xpath=..");
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-end-0"));

        await scroll.EvaluateAsync("box => box.scrollLeft = 150");

        var view = await scroll.EvaluateAsync<double[]>(
            "box => [box.getBoundingClientRect().left + box.clientLeft, box.clientWidth]");
        var select = (await table.Locator("tbody td[data-part=select]").First.BoundingBoxAsync())!;
        var number = table.Locator("tbody td[data-column=Number]").First;
        var start = (await number.BoundingBoxAsync())!;
        var end = (await table.Locator("tbody td[data-column=Quadruple]").First.BoundingBoxAsync())!;
        Assert.Equal(view[0], select.X, 0.5);
        Assert.Equal(select.X + select.Width, start.X, 0.5);
        Assert.Equal(view[0] + view[1], end.X + end.Width, 0.5);
        Assert.True(await number.EvaluateAsync<bool>("cell => document.elementFromPoint(cell.getBoundingClientRect()"
            + ".left + 4, cell.getBoundingClientRect().top + 4)?.closest('td') === cell"));
        Assert.NotEqual("rgba(0, 0, 0, 0)", await number.EvaluateAsync<string>(
            "cell => getComputedStyle(cell).backgroundColor"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedColumns_ShouldScrollAFocusedControlClearOfThem_WhenItWasUnderThem(string browser)
    {
        var page = await OpenAsync(browser, "/pinned-grid");
        var table = Table(page, "Numbers");
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-end-0"));
        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollLeft = 100");
        var sort = table.Locator("th[data-column=double] [data-part=sort]");
        Assert.False(await sort.EvaluateAsync<bool>("button => { const box = button.getBoundingClientRect();"
            + " return button.contains(document.elementFromPoint(box.left + 2, box.top + box.height / 2)); }"));

        await sort.FocusAsync();

        Assert.True(await sort.EvaluateAsync<bool>("button => { const box = button.getBoundingClientRect();"
            + " return button.contains(document.elementFromPoint(box.left + 2, box.top + box.height / 2)); }"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedColumns_ShouldStickPastTheColumnsBefore_WhenAColumnIsPinnedAfterLoading(string browser)
    {
        var page = await OpenAsync(browser, "/pinned-grid");
        var table = Table(page, "Numbers");
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-end-0"));

        await page.GetByRole(AriaRole.Button, new() { Name = "Pin tripled" }).ClickAsync();
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-2"));
        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollLeft = box.scrollWidth");

        var number = (await table.Locator("tbody td[data-column=Number]").First.BoundingBoxAsync())!;
        var triple = (await table.Locator("tbody td[data-column=triple]").First.BoundingBoxAsync())!;
        Assert.Equal(number.X + number.Width, triple.X, 0.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedColumns_ShouldLeaveNoScrollPadding_WhenTheLastIsUnpinned(string browser)
    {
        var page = await OpenAsync(browser, "/pinned-grid");
        var table = Table(page, "Numbers");
        var scroll = table.Locator("xpath=..");
        await Expect(scroll).Not.ToHaveCSSAsync("scroll-padding-left", "auto");

        await page.GetByRole(AriaRole.Button, new() { Name = "Unpin all" }).ClickAsync();

        await Expect(table.Locator("[data-pinned]")).ToHaveCountAsync(0);
        await Expect(scroll).ToHaveCSSAsync("scroll-padding-left", "auto");
        await Expect(scroll).ToHaveCSSAsync("scroll-padding-right", "auto");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PinnedColumns_ShouldPassUnderTheHeader_WhenTheRowsScrollDown(string browser)
    {
        var page = await OpenAsync(browser, "/pinned-grid");
        var table = Table(page, "Numbers");
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-end-0"));

        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollTop = 100");

        foreach (var column in new[] { "Number", "Quadruple" })
        {
            Assert.True(await table.Locator($"thead th[data-column={column}]").EvaluateAsync<bool>(
                "header => { const box = header.getBoundingClientRect();"
                + " return document.elementFromPoint(box.left + 4, box.bottom - 4)?.closest('th') === header; }"));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldShadeEverySelectedRowAlike_WhenStripedRowsAreSelected(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var trails = page.Tb().Grid("Trails");

        await trails.SelectAsync("Pine Hollow loop");
        await trails.SelectAsync("Eagle Ridge traverse");
        await page.Mouse.MoveAsync(0, 0);

        var rows = Table(page, "Trails").Locator("tbody tr[data-part=row]");
        var odd = await rows.Nth(0).EvaluateAsync<string>("row => getComputedStyle(row).backgroundColor");
        await Expect(rows.Nth(1)).ToHaveCSSAsync("background-color", odd);
        Assert.NotEqual(odd, await rows.Nth(3).EvaluateAsync<string>("row => getComputedStyle(row).backgroundColor"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldBeANamedTabStop_WhenAGridWithNoHeightIsTooWide(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");

        var box = ScrollBox(page, "Wide trails");

        await Expect(box).ToHaveAttributeAsync("tabindex", "0");
        await Expect(box).ToHaveAttributeAsync("role", "region");
        await Expect(box).ToHaveAttributeAsync("aria-label", "Wide trails");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldAlreadyBeATabStop_WhenTheGridIsMarkedReady(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenAsync(browser, "/data-grid-scroll");
        // Reads the box's stop as its grid is marked ready, before a later frame could decide it.
        await page.AddInitScriptAsync("""
            new MutationObserver(records => {
                const grid = records.map(record => record.target)
                    .find(target => target.querySelector('table[aria-label="Wide trails"]'));
                if (grid) {
                    window.stopWhenReady = grid.querySelector('[data-part=scroll]').getAttribute('tabindex') ?? 'no stop';
                }
            }).observe(document, { subtree: true, attributes: true, attributeFilter: ['data-ready'] });
            """);

        await page.ReloadAsync();

        await WaitForTheScrollStopAsync(page, "Wide trails");
        Assert.Equal("0", await page.EvaluateAsync<string>("() => window.stopWhenReady"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldFillItsContainerAndScrollItsRows_WhenFillIsSet(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-fill");

        // The grid is as tall as what holds it, its rows' box scrolls under a header in view, and only the rows' box
        // scrolls: not a filling tab's panel, and not the page.
        foreach (var (container, grid) in new[] { ("Box", "Paged trails"), ("Column", "Planned trails") })
        {
            var layout = await ScrollBox(page, grid).EvaluateAsync<string>("""
                (box, container) => {
                    const grid = box.closest('[data-part=grid]'), holder = grid.parentElement;
                    box.scrollTop = 200;
                    const head = grid.querySelector('thead').getBoundingClientRect().top;
                    return [Math.abs(grid.offsetHeight - holder.clientHeight
                            + parseFloat(getComputedStyle(holder).paddingBlockStart)
                            + parseFloat(getComputedStyle(holder).paddingBlockEnd)) < 1,
                        box.scrollTop > 0, Math.abs(head - box.getBoundingClientRect().top) < 1,
                        holder.scrollHeight <= holder.clientHeight,
                        grid.getBoundingClientRect().bottom <= document.querySelector(`[data-testid=${container}]`)
                            .getBoundingClientRect().bottom + 1].join(' ');
                }
                """, container);

            Assert.True(layout == "true true true true true", $"{grid}: {layout}");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldKeepItsHeaderAndThreeRowsAndScrollItsContainer_WhenAFillingGridsContainerIsShort(
        string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-fill");

        // At each size, and under a filter row, the rows' box keeps its header and three rows, or the rows the app
        // asks for, the pager sits below them, inside the grid's own padding and border, and the container scrolls to it.
        foreach (var (grid, rows) in new[] { ("Small short trails", 3), ("Medium short trails", 3),
            ("Large short trails", 3), ("Filtered short trails", 3), ("Five short trails", 5),
            ("Short trails above actions", 3) })
        {
            await WaitForTheScrollStopAsync(page, grid);
            var layout = await ScrollBox(page, grid).EvaluateAsync<string>("""
                async (box, rows) => {
                    const grid = box.closest('[data-part=grid]'), holder = grid.parentElement;
                    const head = grid.querySelector('thead').getBoundingClientRect().height;
                    const row = grid.querySelector('tbody tr').getBoundingClientRect().height;
                    const measure = () => {
                        holder.scrollTop = holder.scrollHeight;
                        const pager = grid.querySelector('[data-part=pager]').getBoundingClientRect();
                        const { paddingBottom, borderBottomWidth } = getComputedStyle(grid);
                        const edge = parseFloat(paddingBottom) + parseFloat(borderBottomWidth);
                        return [Math.abs(box.getBoundingClientRect().height - head - rows * row) < 1,
                            pager.bottom <= grid.getBoundingClientRect().bottom - edge + 1,
                            pager.top >= box.getBoundingClientRect().bottom - 1,
                            holder.scrollHeight > holder.clientHeight,
                            pager.bottom <= holder.getBoundingClientRect().bottom + 1];
                    };
                    // The grid measures its header and its other parts a frame after it's ready.
                    for (let frame = 0; frame < 30 && measure().includes(false); frame++) {
                        await new Promise(requestAnimationFrame);
                    }

                    return measure().join(' ')
                        + ` (box ${box.getBoundingClientRect().height}, head ${head}, row ${row})`;
                }
                """, rows);

            Assert.True(layout.StartsWith("true true true true true ", StringComparison.Ordinal), $"{grid}: {layout}");
        }

        // A grid that is a flex item, as in a full dialog's body, stops shrinking there, so its pager stays inside it
        // and above what follows.
        var above = await ScrollBox(page, "Short trails above actions").EvaluateAsync<bool[]>("""
            box => {
                const grid = box.closest('[data-part=grid]');
                const pager = grid.querySelector('[data-part=pager]').getBoundingClientRect();
                return [pager.bottom <= grid.getBoundingClientRect().bottom + 1,
                    document.querySelector('[data-testid=Actions]').getBoundingClientRect().top >= pager.bottom - 1];
            }
            """);
        Assert.Equal([true, true], above);

        // A part the grid adds later, such as a refused delete's message, raises that floor too.
        var added = await ScrollBox(page, "Short trails above actions").EvaluateAsync<bool[]>("""
            async box => {
                const grid = box.closest('[data-part=grid]');
                const part = grid.insertBefore(document.createElement('div'), grid.firstChild);
                part.style.minBlockSize = '3rem';
                for (let frame = 0; frame < 3; frame++) {
                    await new Promise(requestAnimationFrame);
                }

                const pager = grid.querySelector('[data-part=pager]').getBoundingClientRect();
                const result = [pager.bottom <= grid.getBoundingClientRect().bottom + 1,
                    document.querySelector('[data-testid=Actions]').getBoundingClientRect().top >= pager.bottom - 1];
                part.remove();
                return result;
            }
            """);
        Assert.Equal([true, true], added);

        // A grid that grew with its container shrinks with it again.
        var follows = await ScrollBox(page, "Paged trails").EvaluateAsync<bool>("""
            async box => {
                const grid = box.closest('[data-part=grid]'), holder = grid.parentElement;
                const frames = async () => {
                    for (let frame = 0; frame < 3; frame++) {
                        await new Promise(requestAnimationFrame);
                    }
                };
                holder.style.blockSize = '30rem';
                await frames();
                holder.style.blockSize = '16rem';
                await frames();
                return Math.abs(grid.getBoundingClientRect().height - holder.clientHeight) < 1;
            }
            """);
        Assert.True(follows);

        // Printed, the rows' box holds every row.
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.True(await ScrollBox(page, "Medium short trails")
            .EvaluateAsync<bool>("box => box.scrollHeight <= box.clientHeight + 1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldRunABarUnderItsHeaderWithoutMovingTheRows_WhenRowsReload(string browser)
    {
        var page = await OpenAsync(browser, "/grid-reload");
        // Whether the rows' box, which draws the bar, is what's just inside the header's bottom edge at its far end,
        // and where the first row is, with the scrolling grid's rows scrolled down and sideways.
        const string Layout = """
            table => {
                const box = table.closest('[data-part=scroll]');
                box.scrollTop = 20;
                box.scrollLeft = 200;
                const hit = document.elementFromPoint(box.getBoundingClientRect().left + box.clientWidth - 5,
                    table.tHead.getBoundingClientRect().bottom - 1);
                return `${hit === box} ${table.tBodies[0].rows[0].getBoundingClientRect().top}`;
            }
            """;
        var tables = new[] { "Trails", "Scrolling trails" }
            .Select(name => page.GetByRole(AriaRole.Table, new() { Name = name, Exact = true })).ToArray();
        var before = await Task.WhenAll(tables.Select(table => table.EvaluateAsync<string>(Layout)));
        Assert.All(before, at => Assert.StartsWith("false", at));

        await page.GetByRole(AriaRole.Button, new() { Name = "Reload" }).ClickAsync();

        foreach (var (table, at) in tables.Zip(before))
        {
            await Expect(table).ToHaveAttributeAsync("aria-busy", "true");
            Assert.Equal(at.Replace("false", "true"), await table.EvaluateAsync<string>(Layout));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldNotBeATabStop_WhenItsHeightLeavesTheRowsRoom(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");

        var box = ScrollBox(page, "Fitting trails");

        await Expect(box).Not.ToHaveAttributeAsync("tabindex", "0");
        await Expect(box).Not.ToHaveAttributeAsync("role", "region");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldStopBeingATabStop_WhenItsRowsNoLongerOverflow(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");
        var box = ScrollBox(page, "Tall trails");
        await Expect(box).ToHaveAttributeAsync("tabindex", "0");

        await page.GetByRole(AriaRole.Button, new() { Name = "Keep one row" }).ClickAsync();

        await Expect(box).Not.ToHaveAttributeAsync("tabindex", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldStayOutOfTheTabOrder_WhenAddingAHeightLeavesTheRowsRoom(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");
        var box = ScrollBox(page, "Fitting, then with a height");
        await WaitForTheScrollStopAsync(page, "Fitting, then with a height");
        await Expect(box).Not.ToHaveAttributeAsync("tabindex", "0");

        await page.GetByRole(AriaRole.Button, new() { Name = "Give it a height" }).ClickAsync();

        await Expect(box).ToHaveAttributeAsync("style", new Regex("30rem"));
        await Expect(box).Not.ToHaveAttributeAsync("tabindex", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldKeepItsTabStop_WhenAWideGridLosesItsHeight(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");
        var box = ScrollBox(page, "Wide, then with no height");
        await WaitForTheScrollStopAsync(page, "Wide, then with no height");
        await Expect(box).ToHaveAttributeAsync("tabindex", "0");

        await page.GetByRole(AriaRole.Button, new() { Name = "Take its height away" }).ClickAsync();

        await Expect(box).Not.ToHaveAttributeAsync("style", new Regex("30rem"));
        await Expect(box).ToHaveAttributeAsync("tabindex", "0");
        await Expect(box).ToHaveAttributeAsync("role", "region");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldBeATabStopWithNoRegion_WhenAWideGridHasNoName(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");

        var box = page.Locator("#unnamed [data-part=scroll]");

        await Expect(box).ToHaveAttributeAsync("tabindex", "0");
        await Expect(box).Not.ToHaveAttributeAsync("role", "region");
        await Expect(box).Not.ToHaveAttributeAsync("aria-label", new Regex(".*"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldNotBeATabStop_WhenCellNavigationScrollsIt(string browser)
    {
        var page = await OpenAsync(browser, "/grid-keys");
        await WaitForTheScrollStopAsync(page, "Many numbers");

        var box = ScrollBox(page, "Many numbers");

        await Expect(box).Not.ToHaveAttributeAsync("tabindex", "0");
        Assert.True(await box.EvaluateAsync<bool>("box => box.scrollHeight > box.clientHeight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollBox_ShouldBecomeATabStop_WhenCellNavigationIsTurnedOffOnAWideGrid(string browser)
    {
        var page = await OpenAsync(browser, "/grid-keys");
        await page.SetViewportSizeAsync(200, 600);
        await WaitForTheScrollStopAsync(page, "Grouped numbers");
        var box = ScrollBox(page, "Grouped numbers");
        await Expect(box).Not.ToHaveAttributeAsync("tabindex", "0");

        await page.GetByRole(AriaRole.Button, new() { Name = "Turn off keys" }).ClickAsync();

        await Expect(box).ToHaveAttributeAsync("tabindex", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldHaveNoAccessibilityViolations_WhenItsBoxIsTooWide(string browser)
    {
        var page = await OpenAsync(browser, "/data-grid-scroll");
        await Expect(ScrollBox(page, "Wide trails")).ToHaveAttributeAsync("tabindex", "0");

        var results = await page.Locator("[data-part=scroll]").First.RunAxe();

        Assert.Empty(results.Violations);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldScrollAFocusedControlOutFromUnderItsHeader_WhenTheRowsScrollInAHeight(string browser)
    {
        var page = await OpenAsync(browser, "/pinned-grid");
        var table = Table(page, "Numbers");
        await Expect(table).ToHaveAttributeAsync("style", new Regex("--_tb-data-grid-pin-end-0"));
        var box = table.Locator("tbody tr[data-part=row]").Nth(1).Locator("input[type=checkbox]");
        await box.EvaluateAsync("box => { const scroll = box.closest('.tb-data-grid__scroll');"
            + " const header = box.closest('table').tHead.getBoundingClientRect();"
            + " scroll.scrollTop += box.getBoundingClientRect().top - header.top - 4; }");
        Assert.False(await box.EvaluateAsync<bool>("box => { const at = box.getBoundingClientRect();"
            + " return document.elementFromPoint(at.left + at.width / 2, at.top + at.height / 2) === box; }"));

        await box.FocusAsync();

        Assert.True(await box.EvaluateAsync<bool>("box => { const at = box.getBoundingClientRect();"
            + " return document.elementFromPoint(at.left + at.width / 2, at.top + at.height / 2) === box; }"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldDrawOnlyTheRowsInViewAndCountThemAll_WhenThousandsAreHeld(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var table = Table(page, "Readings");
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToHaveAttributeAsync("aria-rowindex", "3");
        await Expect(table).ToHaveAttributeAsync("aria-rowcount", "10002");
        Assert.InRange(await table.Locator("tbody tr[data-part=row]").CountAsync(), 1, 60);

        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollTop = box.scrollHeight");

        await Expect(table.Locator("tr[aria-rowindex='10002']")).ToContainTextAsync("10000");
        Assert.InRange(await table.Locator("tbody tr[data-part=row]").CountAsync(), 1, 60);
    }

    // Each scroll to the end brings a page more, until a page says no more follow and the rows are counted.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Virtualize_ShouldLoadMoreRowsAsTheyScrollIntoView_WhenTheProviderDoesntCountThem(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-grid");
        var table = Table(page, "Uncounted");
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToContainTextAsync("1");
        await Expect(table).ToHaveAttributeAsync("aria-rowcount", "-1");

        await table.Locator("xpath=..").EvaluateAsync("""
            async box => {
                const reached = () => [...box.querySelectorAll("tbody tr[data-part=row]")]
                    .some(row => row.textContent.trim() === "60");
                for (let tries = 0; tries < 40 && !reached(); tries++) {
                    box.scrollTop = box.scrollHeight;
                    await new Promise(resolve => setTimeout(resolve, 100));
                }
            }
            """);

        await Expect(table.Locator("tbody tr[data-part=row]").Last).ToHaveTextAsync("60");
        await Expect(table).Not.ToHaveAttributeAsync("aria-rowcount", "-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldLoadOnlyTheRowsInViewAndAgainWhenSorted_WhenAProviderGivesThem(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-grid");
        var table = Table(page, "Numbers");
        var asked = page.GetByTestId("asked");
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToContainTextAsync("1");
        Assert.InRange(int.Parse((await asked.InnerTextAsync()).Split(' ')[1]), 1, 50);
        await Expect(table.Locator("[data-part=select-all]")).ToHaveCountAsync(0);

        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollTop = box.scrollHeight");

        await Expect(table.Locator("tr[aria-rowindex='1002']")).ToContainTextAsync("1000");
        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollTop = 0");
        await page.Tb().Grid("Numbers").SortAsync("Number", descending: true);
        await Expect(table.Locator("tr[aria-rowindex='3']")).ToContainTextAsync("1000");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldShowTheRowsAFilterLeaves_WhenFilteredWhileScrolledDown(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-grid");
        var table = Table(page, "Numbers");
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToContainTextAsync("1");
        await table.Locator("xpath=..").EvaluateAsync("box => box.scrollTop = box.scrollHeight");
        await Expect(table.Locator("tr[aria-rowindex='1002']")).ToContainTextAsync("1000");

        await page.Tb().Grid("Numbers").FilterAsync("Number", "5");

        await Expect(table.Locator("tbody tr[data-part=row]")).ToHaveTextAsync(["5"]);
        await Expect(table.Locator("[data-part=empty]")).ToHaveCountAsync(0);
        await Expect(table).ToHaveAttributeAsync("aria-rowcount", "3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldShowTheRowsAFilterLeaves_WhenAnUncountedGridIsFilteredWhileScrolledDown(
        string browser)
    {
        var page = await OpenAsync(browser, "/virtual-grid");
        var table = Table(page, "Uncounted");
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToContainTextAsync("1");
        await table.Locator("xpath=..").EvaluateAsync("""
            async box => {
                const reached = () => [...box.querySelectorAll("tbody tr[data-part=row]")]
                    .some(row => row.textContent.trim() === "60");
                for (let tries = 0; tries < 40 && !reached(); tries++) {
                    box.scrollTop = box.scrollHeight;
                    await new Promise(resolve => setTimeout(resolve, 100));
                }
            }
            """);

        // Every polite announcement is kept, since an empty window past the rows reached could say there are none.
        await page.EvaluateAsync("""
            () => {
                window.said = [];
                new MutationObserver(() => document.querySelectorAll('[role=status]')
                    .forEach(region => window.said.push(region.textContent))).observe(document.body,
                        { subtree: true, childList: true, characterData: true });
            }
            """);

        // The rows ending in 5: 5, 15, 25, 35, 45 and 55.
        await page.Tb().Grid("Uncounted").FilterAsync("Number", "5");

        await Expect(table.Locator("tbody tr[data-part=row]")).ToHaveTextAsync(["5", "15", "25", "35", "45", "55"]);
        await Expect(table.Locator("[data-part=empty]")).ToHaveCountAsync(0);
        Assert.DoesNotContain(await page.EvaluateAsync<string[]>("() => window.said"),
            said => said.Contains("Nothing to show."));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldKeepAStopForTab_WhenTheButtonHoldingItTurnsItselfOff(string browser)
    {
        var page = await OpenAsync(browser, "/grid-keys");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Stops in order" });
        await Expect(page.Locator("[data-part=grid]").Nth(2)).ToHaveAttributeAsync("data-ready", "");
        var visit = grid.GetByRole(AriaRole.Button, new() { Name = "Visit Lake camp" });

        await visit.ClickAsync();

        await Expect(visit).ToBeDisabledAsync();
        await Expect(grid.Locator("[tabindex='0']:not(:disabled)")).ToHaveCountAsync(1);
        await Expect(grid.Locator("[tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldGiveBackEveryTabStop_WhenTurnedOff(string browser)
    {
        var page = await OpenAsync(browser, "/grid-keys");
        await Expect(page.Locator("[data-part=grid]").Nth(1)).ToHaveAttributeAsync("data-ready", "");
        await Expect(page.GetByRole(AriaRole.Grid, new() { Name = "Grouped numbers" }).Locator("button[tabindex='-1']"))
            .Not.ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Turn off keys" }).ClickAsync();

        var table = Table(page, "Grouped numbers");
        await Expect(table.Locator("[tabindex]")).ToHaveCountAsync(0);
        await Expect(table.Locator("[data-tb-tab]")).ToHaveCountAsync(0);
    }

    // A disabled select renders tabindex="-1", and Blazor changes it to 0 when the select is enabled and back to -1,
    // the value the grid gives it, when it's disabled again.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldReachACellsSelectOnlyWhileEnabled_WhenItIsEnabledAndDisabledAgain(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-cell-controls");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Hikes" });
        var cell = grid.Locator("tr[data-key='1'] td[data-column=size]");
        var size = page.GetByRole(AriaRole.Combobox, new() { Name = "Pine Hollow size" });

        await page.GetByRole(AriaRole.Button, new() { Name = "Enable size" }).ClickAsync();
        await Expect(size).Not.ToHaveAttributeAsync("aria-disabled", "true");
        await cell.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "After the grid" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(cell).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(size).ToBeFocusedAsync();
        await Expect(grid.Locator("[tabindex='0']")).ToHaveCountAsync(1);

        await page.GetByRole(AriaRole.Button, new() { Name = "Disable size" }).ClickAsync();
        await Expect(size).ToHaveAttributeAsync("aria-disabled", "true");
        await cell.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(cell).ToBeFocusedAsync();
        await Expect(size).ToHaveAttributeAsync("tabindex", "-1");
    }

    // A cell hands its focus to a lone button, but not to one the page takes out of the tab order, in the row holding
    // the grid's tab stop or another, where the button already has the grid's tabindex="-1".
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldFocusTheCellsUntilTheirButtonsReturn_WhenThePageSkipsLoneButtons(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-cell-controls");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Hikes" });
        var pineCell = grid.Locator("tr[data-key='1'] td[data-column=map]");
        var eagleCell = grid.Locator("tr[data-key='2'] td[data-column=map]");
        var pineMap = grid.GetByRole(AriaRole.Button, new() { Name = "Map of Pine Hollow" });
        var eagleMap = grid.GetByRole(AriaRole.Button, new() { Name = "Map of Eagle Ridge" });
        await pineMap.FocusAsync();
        await Expect(pineMap).ToHaveAttributeAsync("tabindex", "0");

        await page.GetByRole(AriaRole.Button, new() { Name = "Skip maps" }).ClickAsync();
        await Expect(pineCell).ToHaveAttributeAsync("tabindex", "0");
        await Expect(pineMap).ToHaveAttributeAsync("tabindex", "-1");
        await pineCell.FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(eagleCell).ToBeFocusedAsync();
        await Expect(eagleMap).ToHaveAttributeAsync("tabindex", "-1");
        await page.GetByRole(AriaRole.Button, new() { Name = "Tab to maps" }).ClickAsync();
        await Expect(eagleMap).ToHaveAttributeAsync("tabindex", "0");
        await eagleMap.FocusAsync();
        await page.Keyboard.PressAsync("ArrowUp");

        await Expect(pineMap).ToBeFocusedAsync();
        await Expect(grid.Locator("[tabindex='0']")).ToHaveCountAsync(1);
    }

    // The grid writes tabindex as the focus moves, before the page's change to the button has reached its observer.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellNavigation_ShouldFocusTheCell_WhenItsLoneButtonLeavesTheTabOrderJustBeforeFocusMoves(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-cell-controls");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Hikes" });
        var eagleMap = grid.GetByRole(AriaRole.Button, new() { Name = "Map of Eagle Ridge" });

        await grid.EvaluateAsync("""
            grid => {
                grid.querySelector('tr[data-key="2"] td[data-column=map] button').tabIndex = -1;
                grid.querySelector('tr[data-key="2"] td[data-column=size]').focus();
            }
            """);
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(grid.Locator("tr[data-key='2'] td[data-column=map]")).ToBeFocusedAsync();
        await Expect(eagleMap).ToHaveAttributeAsync("tabindex", "-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldSave_WhenFocusLeavesItsField(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail edits" });
        var cell = grid.Locator("tr[data-key='2'] td[data-column=Name]");

        await cell.DblClickAsync();
        await cell.Locator("input").FillAsync("Eagle Ridge");
        await Readout(page, "Last cell saved").ClickAsync();

        await Expect(Readout(page, "Last cell saved")).ToHaveTextAsync("Saved Name of Eagle Ridge.");
        await Expect(cell).ToHaveTextAsync("Eagle Ridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CellEdit_ShouldSelectTheRowOnce_WhenADoubleClickOpensAnEdit(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail edits" });
        var row = grid.Locator("tr[data-key='1']");

        await row.Locator("td[data-column=Name]").DblClickAsync();

        await Expect(row.Locator("[data-part=editor]")).ToHaveCountAsync(1);
        await Expect(row).ToHaveAttributeAsync("aria-selected", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldSave_WhenFocusLeavesTheRow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail rows" });
        var row = grid.Locator("tr[data-key='2']");

        await row.Locator("td[data-column=LengthKm]").DblClickAsync();
        await row.GetByRole(AriaRole.Spinbutton).FillAsync("15");
        await row.Locator("td[data-column=Name] input").ClickAsync();
        await Expect(Readout(page, "Last row saved")).ToHaveTextAsync("No row saved yet.");
        await Readout(page, "Last row saved").ClickAsync();

        await Expect(Readout(page, "Last row saved")).ToHaveTextAsync("Saved Eagle Ridge traverse.");
        await Expect(row.Locator("td[data-column=LengthKm]")).ToHaveTextAsync("15.0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldSave_WhenFocusLeavesTheRowFromACellWithNoField(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail rows" });
        var row = grid.Locator("tr[data-key='3']");

        await row.Locator("td[data-column=Name]").DblClickAsync();
        await row.Locator("td[data-column=Name] input").FillAsync("Cedar Flats loop");
        await row.Locator("td[data-column=Region]").ClickAsync();
        await Expect(Readout(page, "Last row saved")).ToHaveTextAsync("No row saved yet.");
        await Readout(page, "Last row saved").ClickAsync();

        await Expect(Readout(page, "Last row saved")).ToHaveTextAsync("Saved Cedar Flats loop.");
        await Expect(row.Locator("[data-part=editor]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowEdit_ShouldSaveNothing_WhenCancelIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Grid, new() { Name = "Trail rows" });
        var row = grid.Locator("tr[data-key='2']");

        await row.Locator("td[data-column=Name]").DblClickAsync();
        await row.Locator("td[data-column=Name] input").FillAsync("Eagle Ridge");
        // Some browsers, such as Safari, don't focus a pressed button, so pressing one mustn't take focus at all.
        await row.GetByRole(AriaRole.Button, new() { Name = "Cancel editing Eagle Ridge traverse" }).HoverAsync();
        await page.Mouse.DownAsync();
        await Expect(row.Locator("td[data-column=Name] input")).ToBeFocusedAsync();
        await page.Mouse.UpAsync();

        await Expect(row.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await Expect(row.Locator("td[data-column=Name]")).ToHaveTextAsync("Eagle Ridge traverse");
        await Expect(Readout(page, "Last row saved")).ToHaveTextAsync("No row saved yet.");
    }

    private static ILocator ScrollBox(IPage page, string grid) => page.Locator("[data-part=scroll]")
        .Filter(new() { Has = page.Locator($"table[aria-label='{grid}']") });

    private static Task WaitForTheScrollStopAsync(IPage page, string grid) =>
        Expect(page.Locator("[data-part=grid]").Filter(new() { Has = page.Locator($"table[aria-label='{grid}']") }))
            .ToHaveAttributeAsync("data-ready", "");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowContextMenu_ShouldActOnTheRowItOpenedOn_WhenRightClickedOrOpenedWithShiftF10(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var huts = page.GetByRole(AriaRole.Grid, new() { Name = "Huts" });
        var menu = page.GetByRole(AriaRole.Menu, new() { Name = "Hut actions" });
        await Expect(page.Locator(".tb-context-menu:not([data-ready])")).ToHaveCountAsync(0);

        // The menu closes on a scroll, and the scroll Playwright makes before a click is reported a frame later.
        await huts.GetByRole(AriaRole.Gridcell, new() { Name = "Valley hut" }).ScrollIntoViewIfNeededAsync();
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        await huts.GetByRole(AriaRole.Gridcell, new() { Name = "Valley hut" }).ClickAsync(
            new() { Button = MouseButton.Right });
        await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Close Valley hut" }).ClickAsync();
        await Expect(page.GetByLabel("Last action")).ToHaveTextAsync("Closed Valley hut.");

        await huts.GetByRole(AriaRole.Gridcell, new() { Name = "Alder hut" }).ClickAsync();
        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Reserve a bed" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByLabel("Last action")).ToHaveTextAsync("Reserved a bed at Alder hut.");
    }

    // Retry starts a load whose row takes the failed row's place, which takes the focused button with it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Retry_ShouldFocusTheNewRetry_WhenTheLoadFailsAgain(string browser)
    {
        var (page, grid) = await OpenPatrolLogAsync(browser);
        var retry = grid.GetByRole(AriaRole.Button, new() { Name = "Try again" });
        await retry.FocusAsync();
        // The load is too short to catch the table holding focus, so the old button is marked to tell it from the new.
        await retry.EvaluateAsync("button => button.dataset.old = ''");

        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.Locator("[data-part=failed] button:not([data-old])")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Retry_ShouldFocusTheNewBuiltInRetry_WhenTheLoadFailsAgain(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Table, new() { Name = "Patrols" });
        var failNext = page.GetByRole(AriaRole.Checkbox, new() { Name = "Make the next load fail" });
        await Expect(grid.Locator("tbody tr[data-part=row]")).ToHaveCountAsync(2);
        await failNext.CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Load again" }).ClickAsync();
        var retry = grid.GetByRole(AriaRole.Button, new() { Name = "Retry" });
        await Expect(retry).ToBeVisibleAsync();
        await failNext.CheckAsync();
        await retry.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.Locator("[data-part=loading]")).ToBeVisibleAsync();
        await Expect(grid).ToBeFocusedAsync();
        await Expect(grid.Locator("[data-part=failed]")).ToBeVisibleAsync();
        await Expect(retry).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EmptyContent_ShouldLeaveFocusOnTheTable_WhenItsButtonAddsRowsThatHaveNoControls(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Table, new() { Name = "Saved trips" });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid }))
            .ToHaveAttributeAsync("data-ready", "");
        await grid.GetByRole(AriaRole.Button, new() { Name = "Plan a trip" }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.Locator("tbody tr[data-part=row]")).ToHaveCountAsync(1);
        await Expect(grid).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Retry_ShouldLeaveFocusOnTheTable_WhenTheLoadSucceedsWithRowsThatHaveNoControls(string browser)
    {
        var (page, grid) = await OpenPatrolLogAsync(browser);
        await page.GetByRole(AriaRole.Checkbox, new() { Name = "Patrol log online" }).CheckAsync();
        await grid.GetByRole(AriaRole.Button, new() { Name = "Try again" }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(grid.Locator("tbody tr[data-part=row]")).ToHaveCountAsync(2);
        await Expect(grid).ToBeFocusedAsync();
    }

    private async Task<(IPage Page, ILocator Grid)> OpenPatrolLogAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.GetByRole(AriaRole.Table, new() { Name = "Patrol log" });
        await Expect(page.Locator("[data-part=grid]").Filter(new() { Has = grid }))
            .ToHaveAttributeAsync("data-ready", "");
        await Expect(grid.Locator("[data-part=failed]")).ToBeVisibleAsync();
        return (page, grid);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Search_ShouldShowTheRowsHoldingTheText_WhenTypedIntoTheToolbarsField(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var grid = page.Tb().Grid("Trail search");

        await grid.SearchAsync("valley");

        Assert.Equal(["Cedar Flats", "Fern Gully", "Waterfall spur"],
            (await grid.RowsAsync()).Select(row => row[0]));
        await Expect(page.GetByLabel("Searched for")).ToHaveTextAsync("Trails with \"valley\".");
    }
}
