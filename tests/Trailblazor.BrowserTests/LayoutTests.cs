namespace Trailblazor.BrowserTests;

public class LayoutTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldTakeTheFullWidth_WhenViewportIsBelowTheMediumBreakpoint(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-grid", width: 600);

        var first = await BoxAsync(page, "half-first");
        var second = await BoxAsync(page, "half-second");

        Assert.Equal(first.X, second.X, tolerance: 1);
        Assert.True(second.Y > first.Y + first.Height, "The second item should sit below the first.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldTakeItsMediumSpan_WhenViewportIsInTheMediumRange(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-grid", width: 900);

        var grid = await BoxAsync(page, "grid");
        var first = await BoxAsync(page, "half-first");
        var second = await BoxAsync(page, "half-second");

        Assert.Equal(first.Y, second.Y, tolerance: 1);
        Assert.Equal(first.Width, second.Width, tolerance: 1);
        Assert.True(first.Width < grid.Width / 2, "Each half should be narrower than half the grid.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldSpanItsOwnGrid_WhenNestedInAnItemWithAnotherSpan(string browser)
    {
        // 900px is in the medium range, where the parent item spans 6 columns.
        var page = await OpenAtWidthAsync(browser, "/layout-grid", width: 900);

        var nestedGrid = await BoxAsync(page, "nested-grid");
        var nestedItem = await BoxAsync(page, "nested-item");

        Assert.Equal(nestedGrid.Width, nestedItem.Width, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldEndAtTheLastColumn_WhenItStartsInColumnNineAndSpansFour(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-grid", width: 1100);

        var grid = await BoxAsync(page, "grid");
        var end = await BoxAsync(page, "end");

        Assert.Equal(grid.X + grid.Width, end.X + end.Width, tolerance: 1);
        Assert.True(end.Width < grid.Width / 2, "A four-column item should be narrower than half the grid.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldFillTheRestOfItsRow_WhenItGrowsBetweenItemsSizedToTheirContent(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-grid", width: 1100);

        var grid = await BoxAsync(page, "toolbar");
        var label = await BoxAsync(page, "auto");
        var grow = await BoxAsync(page, "grow");
        var find = await page.GetByRole(AriaRole.Button, new() { Name = "Find" }).BoundingBoxAsync();

        Assert.Equal(grid.X, label.X, tolerance: 1);
        Assert.True(label.Width < grid.Width / 6, "The label should be only as wide as its text.");
        Assert.True(grow.X > label.X + label.Width, "The growing item should follow the label.");
        Assert.Equal(grid.X + grid.Width, find!.X + find.Width, tolerance: 1);
        Assert.Equal(label.Y, grow.Y, tolerance: grow.Height);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldTakeItsOffsetFromTheMediumBreakpoint_WhenOnlyOffsetMdIsSet(string browser)
    {
        var narrow = await OpenAtWidthAsync(browser, "/layout-grid", width: 600);
        var wide = await OpenAtWidthAsync(browser, "/layout-grid", width: 900);

        var narrowGrid = await BoxAsync(narrow, "grid");
        var narrowItem = await BoxAsync(narrow, "centered");
        var grid = await BoxAsync(wide, "grid");
        var item = await BoxAsync(wide, "centered");

        Assert.Equal(narrowGrid.X, narrowItem.X, tolerance: 1);
        Assert.Equal(item.X - grid.X, grid.X + grid.Width - (item.X + item.Width), tolerance: 1);
        Assert.True(item.X > grid.X + 1, "From medium up the item should leave two columns before it.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GridItem_ShouldTakeItsSpanAndOffset_WhenTheGridHasNoGap(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/zero-gap-grid", width: 1100);

        var grid = await BoxAsync(page, "grid");
        var first = await BoxAsync(page, "first");
        var second = await BoxAsync(page, "second");

        Assert.Equal(grid.Width / 2, first.Width, tolerance: 1);
        Assert.Equal(grid.Width / 4, second.Width, tolerance: 1);
        Assert.Equal(grid.X + grid.Width, second.X + second.Width, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Stack_ShouldBeAColumnBelowTheBreakpointAndARowFromIt_WhenRowFromIsSet(string browser)
    {
        var narrow = await OpenAtWidthAsync(browser, "/layout-stack", width: 600);
        var wide = await OpenAtWidthAsync(browser, "/layout-stack", width: 900);

        var (narrowFirst, narrowLast) = await FirstAndLastLinkAsync(narrow);
        var (first, last) = await FirstAndLastLinkAsync(wide);

        Assert.True(narrowLast.Y > narrowFirst.Y + narrowFirst.Height, "Below medium the links should stack.");
        Assert.Equal(first.Y, last.Y, tolerance: 1);
        Assert.True(last.X > first.X + first.Width, "From medium up the links should sit in a row.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Layouts_ShouldBeListsOfItems_WhenRenderedAsListElements(string browser)
    {
        var page = await OpenAsync(browser, "/layout-grid");
        var stack = await OpenAsync(browser, "/layout-stack");

        await Expect(page.GetByRole(AriaRole.List, new() { Name = "Trails nearby" }).GetByRole(AriaRole.Listitem))
            .ToHaveCountAsync(3);
        await Expect(page.Locator("ul.tb-grid > li.tb-grid-item")).ToHaveCountAsync(3);
        await Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(3);
        await Expect(stack.GetByRole(AriaRole.Navigation, new() { Name = "Trail sections" })
            .GetByRole(AriaRole.List).GetByRole(AriaRole.Listitem)).ToHaveCountAsync(3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Spacer_ShouldPushTheNextItemToTheEnd_WhenInARowStack(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-spacer", width: 1100);

        var toolbar = await BoxAsync(page, "toolbar");
        var end = await BoxAsync(page, "toolbar-end");

        Assert.Equal(toolbar.X + toolbar.Width, end.X + end.Width, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FieldRow_ShouldPutEveryBoxOnOneLineAndCenterTheButtons_WhenFieldsShowDifferentMessages(
        string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-field-row", width: 1200);
        var controls = page.Locator(".tb-field-row").First.Locator("[data-part=control]");

        var boxes = new List<LocatorBoundingBoxResult>();
        for (var index = 0; index < await controls.CountAsync(); index++)
        {
            boxes.Add((await controls.Nth(index).BoundingBoxAsync())!);
        }

        var button = (await page.GetByRole(AriaRole.Button, new() { Name = "Look up" }).BoundingBoxAsync())!;
        var icon = (await page.GetByRole(AriaRole.Button, new() { Name = "Clear" }).BoundingBoxAsync())!;
        var middle = boxes[0].Y + boxes[0].Height / 2;
        Assert.Equal(5, boxes.Count);
        Assert.All(boxes, box => Assert.Equal(boxes[0].Y, box.Y, tolerance: 1));
        Assert.Equal(middle, button.Y + button.Height / 2, tolerance: 1);
        Assert.Equal(middle, icon.Y + icon.Height / 2, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FieldRow_ShouldKeepEachBoxItsOwnHeightAndPutABoxlessFieldOnTheirLine_WhenOneBoxIsTaller(
        string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-field-row", width: 1200);
        var mixed = page.GetByTestId("mixed");
        var controls = mixed.Locator("[data-part=control]");

        var single = (await controls.Nth(0).BoundingBoxAsync())!;
        var lines = (await controls.Nth(1).BoundingBoxAsync())!;
        var plain = (await page.Locator(".tb-field-row [data-part=control]").First.BoundingBoxAsync())!;
        var upload = (await mixed.Locator(".tb-field:not(:has(> [data-part=control]))").BoundingBoxAsync())!;

        Assert.Equal(single.Y, lines.Y, tolerance: 1);
        // A file upload has no box, so it sits on the boxes' line, label and all, rather than putting its label above.
        Assert.True(upload.Y >= single.Y - 1, "The file upload should start on the boxes' line.");
        Assert.Equal(plain.Height, single.Height, tolerance: 1);
        Assert.True(lines.Height > single.Height * 2, "The four-line box should be taller than the one-line box.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FieldRow_ShouldPutEachLabelBeforeItsBoxUntilTheWindowIsNarrow_WhenLabelPositionIsStart(
        string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-field-row", width: 1200);
        var row = page.GetByTestId("labels-start");
        async Task<(LocatorBoundingBoxResult Label, LocatorBoundingBoxResult Box)> LabelAndBox(string label)
        {
            var field = row.Locator(".tb-field").Filter(new() { Has = page.GetByLabel(label) });
            return ((await field.Locator("[data-part=label]").BoundingBoxAsync())!,
                (await field.Locator("[data-part=control]").BoundingBoxAsync())!);
        }

        var (fromLabel, fromBox) = await LabelAndBox("From");
        var (_, toBox) = await LabelAndBox("To");
        Assert.True(fromLabel.X + fromLabel.Width <= fromBox.X, "The label should end before its box starts.");
        Assert.InRange(fromLabel.Y + fromLabel.Height / 2, fromBox.Y, fromBox.Y + fromBox.Height);
        Assert.Equal(fromBox.Y, toBox.Y, 1.0);

        await page.SetViewportSizeAsync(500, 800);

        var (narrowLabel, narrowBox) = await LabelAndBox("From");
        Assert.True(narrowLabel.Y + narrowLabel.Height <= narrowBox.Y, "The label should be above its box.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FieldRow_ShouldKeepEachBoxInsideItsColumn_WhenTheColumnIsNarrowerThanTheInput(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/layout-field-row", width: 1200);
        // The climb's column is 6rem, narrower than a text box's natural width.
        var field = page.Locator(".tb-field-row .tb-field")
            .Filter(new() { Has = page.GetByLabel("Longest day's climb in meters") });

        var column = (await field.BoundingBoxAsync())!;
        var box = (await field.Locator("[data-part=control]").BoundingBoxAsync())!;

        Assert.Equal(column.Width, box.Width, tolerance: 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FieldRowErrorsExample_ShouldKeepEachFieldClearOfTheNext_WhenShownOnAPhone(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/examples/field-row", width: 390);
        var fields = page.Locator(".tb-field-row").Filter(new() { Has = page.GetByLabel("ZIP code") })
            .Locator(".tb-field");

        // Where each field's label text, box and text box start and end, as drawn, even where they overflow a column
        // that is too narrow.
        var spans = await fields.EvaluateAllAsync<double[][]>("""
            fields => fields.map(field => {
                const label = document.createRange();
                label.selectNodeContents(field.querySelector('[data-part=label]'));
                const parts = [label, ...field.querySelectorAll('[data-part=control], [data-part=control] input')]
                    .map(part => part.getBoundingClientRect());
                return [Math.min(...parts.map(part => part.left)), Math.max(...parts.map(part => part.right))];
            })
            """);

        Assert.Equal(3, spans.Length);
        for (var i = 1; i < spans.Length; i++)
        {
            Assert.True(spans[i - 1][1] <= spans[i][0],
                $"Field {i} ends {spans[i - 1][1] - spans[i][0]}px into the next.");
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Layout_ShouldFollowItsBoxInsteadOfTheWindow_WhenTheBoxHasItsOwnBreakpoints(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/own-breakpoints", width: 1400);
        await ExpectLayoutAsync(page, "page", wide: true);
        await ExpectLayoutAsync(page, "wide", wide: true);
        await ExpectLayoutAsync(page, "pane", wide: false);
        await ExpectLayoutAsync(page, "panel", wide: false);
        await ExpectLayoutAsync(page, "drawer", wide: false);

        await page.SetViewportSizeAsync(600, 900);
        await ExpectLayoutAsync(page, "page", wide: false);
        await ExpectLayoutAsync(page, "wide", wide: true);
    }

    private static async Task ExpectLayoutAsync(IPage page, string name, bool wide)
    {
        await Expect(page.GetByTestId($"{name}-from")).ToBeVisibleAsync(new() { Visible = wide });
        await Expect(page.GetByTestId($"{name}-below")).ToBeVisibleAsync(new() { Visible = !wide });
        foreach (var kind in new[] { "item", "stacked" })
        {
            var first = await BoxAsync(page, $"{name}-{kind}-1");
            var second = await BoxAsync(page, $"{name}-{kind}-2");
            Assert.True(wide == Math.Abs(first.Y - second.Y) < 1, $"{name}'s {kind}s are at {first.Y} and {second.Y}.");
        }

        var field = page.GetByTestId($"{name}-fields");
        var label = (await field.Locator("[data-part=label]").BoundingBoxAsync())!;
        var box = (await field.Locator("[data-part=control]").BoundingBoxAsync())!;
        Assert.True(wide == label.Y + label.Height > box.Y, $"{name}'s label is at {label.Y} and its box at {box.Y}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DataGrid_ShouldStillStackItsRows_WhenItHasItsOwnBreakpoints(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/own-breakpoints", width: 1400);

        await Expect(page.GetByRole(AriaRole.Table, new() { Name = "Trails" }).Locator("tbody tr"))
            .ToHaveCSSAsync("display", "flex");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldShowAsManyEqualColumnsAsFit_WhenGivenAMinColumnWidth(string browser)
    {
        var page = await OpenAtWidthAsync(browser, "/examples/grid/fit", width: 1400);
        var cards = page.Locator(".tb-grid--fit > li");

        var wide = await BoxesAsync();
        await page.SetViewportSizeAsync(390, 900);
        var narrow = await BoxesAsync();

        Assert.All(wide, box => Assert.Equal(wide[0].Width, box.Width, tolerance: 1));
        Assert.True(wide[0].Width >= 14 * 16, $"A column was {wide[0].Width}px.");
        Assert.True(wide.Count(box => Math.Abs(box.Y - wide[0].Y) < 1) > 1, "The cards should share a row.");
        Assert.Single(narrow, box => Math.Abs(box.Y - narrow[0].Y) < 1);

        async Task<List<LocatorBoundingBoxResult>> BoxesAsync()
        {
            var boxes = new List<LocatorBoundingBoxResult>();
            foreach (var card in await cards.AllAsync())
            {
                boxes.Add((await card.BoundingBoxAsync())!);
            }

            return boxes;
        }
    }

    private Task<IPage> OpenAtWidthAsync(string browser, string path, int width) =>
        OpenAsync(browser, path, new() { ViewportSize = new() { Width = width, Height = 900 } });

    private static async Task<(LocatorBoundingBoxResult First, LocatorBoundingBoxResult Last)> FirstAndLastLinkAsync(
        IPage page)
    {
        var links = page.GetByTestId("sections").GetByRole(AriaRole.Link);
        return ((await links.First.BoundingBoxAsync())!, (await links.Last.BoundingBoxAsync())!);
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(IPage page, string testId) =>
        await page.GetByTestId(testId).BoundingBoxAsync()
        ?? throw new InvalidOperationException($"{testId} is not visible.");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StackItem_ShouldTakeTheRoomTheOtherItemsLeave_WhenGrown(string browser)
    {
        var page = await OpenAsync(browser, "/examples/stack/grow");
        var item = page.Locator(".tb-stack-item--grow");

        var row = (await page.Locator(".tb-stack--row").Filter(new() { Has = item }).BoundingBoxAsync())!;
        var grown = (await item.BoundingBoxAsync())!;
        var field = (await item.Locator(".tb-field").BoundingBoxAsync())!;
        var start = (await page.GetByRole(AriaRole.Button, new() { Name = "Start", Exact = true })
            .BoundingBoxAsync())!;

        Assert.Equal(row.X, grown.X, 1.0);
        Assert.Equal(row.X + row.Width, start.X + start.Width, 1.0);
        Assert.True(grown.Width > row.Width / 2, $"The grown item is {grown.Width}px of a {row.Width}px row.");
        Assert.Equal(grown.Width, field.Width, 1.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldKeepEachItemAtItsOwnHeightUntilStretched_WhenAlignedToTheStart(string browser)
    {
        var page = await OpenAsync(browser, "/examples/grid/align");
        var cards = page.Locator(".tb-card");
        await Expect(cards).ToHaveCountAsync(2);

        var shortCard = (await cards.First.BoundingBoxAsync())!;
        var tallCard = (await cards.Last.BoundingBoxAsync())!;
        await page.GetByRole(AriaRole.Switch, new() { Name = "Keep each card at its own height" }).ClickAsync();

        Assert.Equal(shortCard.Y, tallCard.Y, 1.0);
        Assert.True(shortCard.Height < tallCard.Height - 10,
            $"The short card is {shortCard.Height}px, the tall one {tallCard.Height}px.");
        // Stretched, the cards of a row are as tall as each other.
        await page.WaitForFunctionAsync("""
            () => {
                const [first, second] = document.querySelectorAll('.tb-card');
                return Math.abs(first.offsetHeight - second.offsetHeight) < 1;
            }
            """);
    }
}
