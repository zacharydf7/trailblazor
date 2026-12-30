using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeGridTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldLeaveFocusOnTheCellChosen_WhenItTakesFocusBeforeTheOpenedRowsChildrenArrive(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");
        await Toggle(page, "Folders", "Docs").FocusAsync();

        // Focusing Music's size stands in for a click on it while the server is still drawing Docs' children.
        await page.EvaluateAsync("""
            () => {
                const toggle = document.activeElement;
                for (const key of ['ArrowRight', 'ArrowDown']) {
                    toggle.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
                }

                document.querySelector("[aria-label='Folders'] tr[data-key='Music'] td:last-child").focus();
            }
            """);

        await Expect(grid.Row("Notes")).ToHaveCountAsync(1);
        await Expect(await grid.CellAsync("Music", "Size")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Text_ShouldBeLevelAcrossARow_WhenTheRowHasAToggleOrNone(string browser)
    {
        var page = await OpenReadyAsync(browser);

        foreach (var row in new[] { "Docs", "Music" })
        {
            var tops = await page.Locator($"[aria-label='Folders'] tr[data-key='{row}']").EvaluateAsync<double[]>("""
                row => [...row.cells].map(cell => {
                    const walker = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT,
                        node => node.data.trim() ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP);
                    const range = document.createRange();
                    range.selectNodeContents(walker.nextNode());
                    return range.getBoundingClientRect().top;
                })
                """);
            Assert.Equal(2, tops.Length);
            Assert.Equal(tops[1], tops[0], tolerance: 0.25);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGoIntoTheLoadedChildren_WhenDownIsPressedWhileTheyLoad(string browser)
    {
        var page = await OpenAsync(browser, "/grid-lazy-tree");
        var grid = page.Tb().Grid("Folders");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        await Toggle(page, "Folders", "Docs").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowDown");

        // Notes may have children of its own, so its first cell hands focus to its button.
        await Expect(Toggle(page, "Folders", "Notes")).ToBeFocusedAsync();
        await Expect(grid.Row("Docs")).Not.ToHaveAttributeAsync("aria-busy", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task ExpandAsync_ShouldReturn_WhenALazyRowLoadsNoChildren(string browser) =>
        ExpandsALazyRowWithNoChildrenAsync(browser, "/grid-lazy-tree");

    // In WebAssembly the grid's count of answers reached the helper's mark before the row's children had loaded, so the
    // helper also waits for the row to stop being busy. The slow link only slows the circuit, which this page lacks.
    [Theory, ClassData(typeof(AllBrowsers))]
    public Task ExpandAsync_ShouldReturn_WhenALazyRowLoadsNoChildrenInWebAssembly(string browser)
    {
        Assert.SkipWhen(GetType() != typeof(TreeGridTests), "A WebAssembly page has no circuit for the slow link.");
        return ExpandsALazyRowWithNoChildrenAsync(browser, "/grid-lazy-tree?mode=webassembly");
    }

    private async Task ExpandsALazyRowWithNoChildrenAsync(string browser, string path)
    {
        var page = await OpenAsync(browser, path);
        var grid = page.Tb().Grid("Folders");

        await grid.ExpandAsync("Docs");
        await grid.ExpandAsync("Notes");

        Assert.Null(await grid.Row("Notes").GetAttributeAsync("aria-expanded"));
        await Expect(grid.Row("Plans")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveOnAtOnce_WhenDownWaitsForChildrenThatFailToLoad(string browser)
    {
        var page = await OpenAsync(browser, "/grid-lazy-tree");
        await Expect(page.Locator("[data-part=grid]")).ToHaveAttributeAsync("data-ready", "");
        await Toggle(page, "Folders", "Photos").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowDown");

        // The load takes 400 ms; Down gives up waiting only after 5 seconds if the failure goes unseen.
        await Expect(page.Tb().Grid("Folders").Row("Music").Locator("td").First)
            .ToBeFocusedAsync(new() { Timeout = 2500 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldOpenAndCloseRowsAndGoToTheirParent_WhenPressedOnTheFirstCell(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");
        var docs = Toggle(page, "Folders", "Docs");
        await docs.FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(docs).ToBeFocusedAsync();
        await Expect(page.GetByLabel("Open rows")).ToHaveTextAsync("Docs");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(await grid.CellAsync("Docs", "Size")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(await grid.CellAsync("Notes", "Name")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(docs).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(grid.Row("Notes")).ToHaveCountAsync(0);
        await Expect(docs).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(docs).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByLabel("Open rows")).ToHaveTextAsync("Docs");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldOpenThenMoveOn_WhenRightIsPressedTwiceQuickly(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");
        await Toggle(page, "Folders", "Photos").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(await grid.CellAsync("Photos", "Size")).ToBeFocusedAsync();
        await Expect(page.GetByLabel("Open rows")).ToHaveTextAsync("Photos");
        await Expect(grid.Row("Trips")).ToHaveAttributeAsync("aria-level", "2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandAsync_ShouldOpenTheRowOnce_WhenCalledTwice(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");

        await grid.ExpandAsync("Docs");
        await grid.ExpandAsync("Docs");
        await Expect(grid.Row("Notes")).ToHaveAttributeAsync("aria-level", "2");
        await grid.CollapseAsync("Docs");
        await grid.CollapseAsync("Docs");

        await Expect(grid.Row("Notes")).ToHaveCountAsync(0);
        await Expect(page.GetByLabel("Open rows")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldSwapLeftAndRight_WhenTheGridIsRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders right to left");
        var docs = Toggle(page, "Folders right to left", "Docs");
        await docs.FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(await grid.CellAsync("Notes", "Name")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(docs).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Left_ShouldGoToTheParentRow_WhenItIsScrolledOutOfAVirtualizedGrid(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Many files");
        var archive = Toggle(page, "Many files", "Archive");
        // Until the rows are measured, the box is too short to scroll to the last row.
        await page.WaitForFunctionAsync("box => box.scrollHeight > box.clientHeight * 10",
            await page.Locator("[data-part=scroll]").Filter(new() { Has = archive }).ElementHandleAsync());
        await archive.FocusAsync();

        await page.Keyboard.PressAsync("Control+End");
        await Expect(await grid.CellAsync("File 200", "Size")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(await grid.CellAsync("File 200", "Name")).ToBeFocusedAsync();
        await Expect(archive).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(archive).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toggle_ShouldLoadTheChildrenInPlace_WhenARowDeepInAVirtualizedProvidersTreeOpens(string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-tree");
        var grid = page.GetByRole(AriaRole.Treegrid, new() { Name = "Archive" });
        await Expect(Toggle(page, "Archive", "Folder 1")).ToBeVisibleAsync();
        var box = await page.Locator("[data-part=scroll]").Filter(new() { Has = grid }).ElementHandleAsync();
        // Down in steps to near folder 3,700 of 5,000.
        for (var step = 1; step <= 5; step++)
        {
            await box.EvaluateAsync("(box, part) => box.scrollTop = box.scrollHeight * part", step * 0.148);
            await page.WaitForTimeoutAsync(100);
        }

        var toggle = Toggle(page, "Archive", "Folder 3700");
        await toggle.EvaluateAsync("toggle => toggle.scrollIntoView({ block: 'center' })");
        var folder = await grid.Locator("tr[aria-rowindex='3701']").ElementHandleAsync();
        Assert.Equal("3700", await folder.GetAttributeAsync("data-key"));
        var top = await folder.EvaluateAsync<double>(
            "(row, box) => row.getBoundingClientRect().top - box.getBoundingClientRect().top", box);
        var scrollTop = await box.EvaluateAsync<double>("box => box.scrollTop");

        await toggle.ClickAsync();
        var first = grid.Locator("tr[data-key='137001']");
        await Expect(first).ToBeVisibleAsync();

        Assert.True(await page.EvaluateAsync<double>(GridProviderGroupTests.MostMoved,
            new object[] { folder, box, top, scrollTop }) < 1.5);
        Assert.Equal("3702", await first.GetAttributeAsync("aria-rowindex"));
        Assert.Equal("2", await first.GetAttributeAsync("aria-level"));
        Assert.Equal("5004", await grid.GetAttributeAsync("aria-rowcount"));
        var under = await first.EvaluateAsync<double>(
            "(row, folder) => row.getBoundingClientRect().top - folder.getBoundingClientRect().bottom", folder);
        Assert.InRange(under, -1.5, 1.5);
        await Expect(toggle).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(first.Locator("td[data-column=Name]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(toggle).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(toggle).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(first).ToHaveCountAsync(0);
        await Expect(grid).ToHaveAttributeAsync("aria-rowcount", "5001");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(first).ToBeVisibleAsync();
        await Expect(toggle).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ExpandAsync_ShouldScrollToTheRowAndWaitForItsChildren_WhenAVirtualizedProvidersTreeHasItFarDown(
        string browser)
    {
        var page = await OpenAsync(browser, "/grid-virtual-tree");
        var grid = page.Tb().Grid("Archive");
        await Expect(Toggle(page, "Archive", "Folder 1")).ToBeVisibleAsync();

        await grid.ExpandAsync("Folder 4000");

        await Expect(grid.Row("File 4000.1")).ToHaveAttributeAsync("aria-rowindex", "4002");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toggle_ShouldOpenTheRowWithoutEditing_WhenTheFirstColumnIsEditable(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Editable folders");
        var docs = Toggle(page, "Editable folders", "Docs");
        var editor = page.GetByRole(AriaRole.Treegrid, new() { Name = "Editable folders" }).Locator("[data-part=editor]");
        await docs.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(grid.Row("Notes")).ToHaveAttributeAsync("aria-level", "2");
        await docs.DblClickAsync();
        // The server answers events in order, so once Photos opens it has handled the double-click. The click is sent
        // without moving focus, which would save and close an edit the double-click had opened.
        await Toggle(page, "Editable folders", "Photos").DispatchEventAsync("click");
        await Expect(grid.Row("Trips")).ToHaveAttributeAsync("aria-level", "2");
        await Expect(grid.Row("Notes")).ToHaveAttributeAsync("aria-level", "2");
        await Expect(editor).ToHaveCountAsync(0);
        await docs.FocusAsync();
        await page.Keyboard.PressAsync("F2");
        await Expect(editor).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Expect(editor).ToHaveCountAsync(0);
        await docs.FocusAsync();
        await page.Keyboard.PressAsync("x");

        await Expect(editor.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("x");
    }

    private static ILocator Toggle(IPage page, string grid, string row) =>
        page.GetByRole(AriaRole.Treegrid, new() { Name = grid, Exact = true })
            .GetByRole(AriaRole.Button, new() { Name = $"Rows under {row}", Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/tree-grid");
        await Expect(page.Locator("[data-part=grid]")).ToHaveCountAsync(4);
        await Expect(page.Locator("[data-part=grid]:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }
}
