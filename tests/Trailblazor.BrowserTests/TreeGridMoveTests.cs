using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeGridMoveTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveARowBeforeAnotherAndSaySo_WhenItsHandleIsDroppedOnTheOthersTopEdge(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Grid("Folders").DragRowBeforeAsync("Music", "Photos");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Music", "Photos"]);
        await Expect(Said(page)).ToHaveTextAsync("Music moved before Photos.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveARowAfterAnother_WhenItsHandleIsDroppedOnTheOthersBottomEdge(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Grid("Folders").DragRowAfterAsync("Docs", "Photos");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Photos", "Docs", "Music"]);
        await Expect(Said(page)).ToHaveTextAsync("Docs moved after Photos.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveARowIntoAnotherAndOpenIt_WhenItsHandleIsDroppedOnTheOthersMiddle(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Grid("Folders").DragRowIntoAsync("Docs", "Photos");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Photos", "Trips", "Docs", "Music"]);
        await Expect(page.Tb().Grid("Folders").Row("Docs")).ToHaveAttributeAsync("aria-level", "2");
        await Expect(Said(page)).ToHaveTextAsync("Docs moved into Photos.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveARowAfterAnOpenRow_WhenDroppedOnItsLastRowsBottomEdgeUnderItsIndent(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");
        await grid.ExpandAsync("Docs");
        var from = (await Handle(page, "Music").BoundingBoxAsync())!;
        var plans = (await grid.Row("Plans").BoundingBoxAsync())!;
        // Half an indent in from where Docs' level starts: Plans' toggle less its one indent.
        var x = await grid.Row("Plans").Locator(".tb-data-grid__tree").EvaluateAsync<float>(
            "toggle => toggle.getBoundingClientRect().left "
            + "- parseFloat(getComputedStyle(toggle).marginInlineStart) / 2");

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, plans.Y + plans.Height * 0.9f, new() { Steps = 10 });
        await Expect(grid.Row("Plans")).ToHaveAttributeAsync("data-drop-level", "0");
        // The line starts in the tree cell where Docs' own toggle does.
        var (line, docs) = await LineStartAsync(grid.Row("Plans"), grid.Row("Docs"));
        Assert.InRange(line, docs - 1, docs + 1);
        await page.Mouse.UpAsync();

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Music", "Photos"]);
        await Expect(Said(page)).ToHaveTextAsync("Music moved after Docs.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveARowAfterAnOpenRow_WhenDroppedUnderItsIndentRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders right to left");
        await grid.ExpandAsync("Docs");
        var from = (await Handle(page, "Music", "Folders right to left").BoundingBoxAsync())!;
        var plans = (await grid.Row("Plans").BoundingBoxAsync())!;
        var x = await grid.Row("Plans").Locator(".tb-data-grid__tree").EvaluateAsync<float>(
            "toggle => toggle.getBoundingClientRect().right "
            + "+ parseFloat(getComputedStyle(toggle).marginInlineStart) / 2");

        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, plans.Y + plans.Height * 0.9f, new() { Steps = 10 });
        await Expect(grid.Row("Plans")).ToHaveAttributeAsync("data-drop-level", "0");
        var (line, docs) = await LineStartAsync(grid.Row("Plans"), grid.Row("Docs"));
        Assert.InRange(line, docs - 1, docs + 1);
        await page.Mouse.UpAsync();

        await Expect(Rows(page, "Folders right to left"))
            .ToHaveTextAsync(["Docs", "Notes", "Plans", "Music", "Photos"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragRowAfterAsync_ShouldMoveAfterTheBranchsLastRow_WhenItDragsAlongTheHandles(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");
        await grid.ExpandAsync("Docs");

        await grid.DragRowAfterAsync("Music", "Plans");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Music", "Photos"]);
        await Expect(grid.Row("Music")).ToHaveAttributeAsync("aria-level", "2");
        await Expect(Said(page)).ToHaveTextAsync("Music moved after Plans.");
    }

    // The screen x of the start edge (right in a right-to-left grid) of the line drawn on the row and of the other
    // row's toggle, or -1 for the line when none is drawn.
    private static async Task<(float Line, float Toggle)> LineStartAsync(ILocator row, ILocator other)
    {
        const string Start = """
            row => {
                const cell = row.querySelector(':scope > [data-part="tree-cell"]');
                const after = getComputedStyle(cell, '::after');
                const box = cell.getBoundingClientRect();
                return after.borderBottomWidth === '0px' ? -1 : getComputedStyle(cell).direction === 'rtl'
                    ? box.right - parseFloat(after.right) : box.left + parseFloat(after.left);
            }
            """;
        var line = await row.EvaluateAsync<float>(Start);
        var toggle = await other.Locator(".tb-data-grid__tree").EvaluateAsync<float>(
            "toggle => getComputedStyle(toggle).direction === 'rtl' ? toggle.getBoundingClientRect().right "
            + ": toggle.getBoundingClientRect().left");
        return (line, toggle);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMarkTheDropPlaceAndShowWhyItsRefused_WhenTheRowIsHeldWhereItMayNotGo(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");
        var from = (await Handle(page, "Photos").BoundingBoxAsync())!;
        var docs = (await grid.Row("Docs").BoundingBoxAsync())!;
        var music = (await grid.Row("Music").BoundingBoxAsync())!;
        var x = from.X + from.Width / 2;

        await page.Mouse.MoveAsync(x, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, docs.Y + docs.Height * 0.1f, new() { Steps = 10 });
        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("data-drop", "before");
        await page.Mouse.MoveAsync(x, docs.Y + docs.Height * 0.9f, new() { Steps = 4 });
        await Expect(grid.Row("Docs")).ToHaveAttributeAsync("data-drop", "after");
        await page.Mouse.MoveAsync(x, music.Y + music.Height / 2, new() { Steps = 10 });
        await Expect(grid.Row("Music")).ToHaveAttributeAsync("data-drop", "inside");
        await Expect(grid.Row("Music")).ToHaveAttributeAsync("data-drop-refused", "");
        await Expect(page.Locator("[data-part=drop-reason]").First).ToHaveTextAsync("Music holds no folders.");
        await Expect(page.Locator("[data-part=drop-reason]").First).ToBeVisibleAsync();
        await page.Mouse.UpAsync();

        await Expect(Said(page)).ToHaveTextAsync("Music holds no folders.");
        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Photos", "Music"]);
        await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheRowAndKeepFocusOnItsHandle_WhenPressedOnTheHandle(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Handle(page, "Music").FocusAsync();

        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Music", "Photos"]);
        await Expect(Handle(page, "Music")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Music", "Photos"]);
        await Expect(Said(page)).ToHaveTextAsync("Music moved into Docs.");
        await Expect(Handle(page, "Music")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Music", "Photos"]);
        await Expect(page.Tb().Grid("Folders").Row("Music")).ToHaveAttributeAsync("aria-level", "1");
        await Expect(Said(page)).ToHaveTextAsync("Music moved after Docs.");
        await Expect(Handle(page, "Music")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowDown");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Photos", "Music"]);
        await Expect(Said(page)).ToHaveTextAsync("Music moved after Photos.");
        await Expect(Handle(page, "Music")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldOpenTheHandlesMenuWhoseItemMovesTheRow_WhenPressedOnTheHandle(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Handle(page, "Music").FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        var moveUp = page.GetByRole(AriaRole.Menuitem, new() { Name = "Move up", Exact = true });
        await Expect(moveUp).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Docs", "Music", "Photos"]);
        await Expect(Said(page)).ToHaveTextAsync("Music moved before Photos.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldSwapLeftAndRight_WhenTheGridIsRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Handle(page, "Photos", "Folders right to left").FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");

        await Expect(Rows(page, "Folders right to left")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Photos",
            "Music"]);
        await Expect(page.Tb().Grid("Folders right to left").Row("Photos")).ToHaveAttributeAsync("aria-level", "2");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");

        await Expect(page.Tb().Grid("Folders right to left").Row("Photos")).ToHaveAttributeAsync("aria-level", "1");
        await Expect(Rows(page, "Folders right to left")).ToHaveTextAsync(["Docs", "Notes", "Plans", "Photos",
            "Music"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveRowInAsync_ShouldMoveTheRowIntoTheRowAbove_WhenChosenFromItsHandleMenu(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var grid = page.Tb().Grid("Folders");

        await grid.MoveRowInAsync("Photos");
        await grid.MoveRowOutAsync("Photos");
        await grid.MoveRowDownAsync("Docs");
        await grid.MoveRowUpAsync("Music");

        await Expect(Rows(page, "Folders")).ToHaveTextAsync(["Photos", "Music", "Docs", "Notes", "Plans"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldDropAfterAFileAndIntoAFolder_WhenTreeRowMovePositionsTellThemApart(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-grid");
        var grid = page.Tb().Grid("Trip documents");
        await Expect(Rows(page, "Trip documents")).ToHaveTextAsync(["Maps", "Budget", "Packing list", "Notes"]);

        // Just below a file's middle, where a folder would take the row into it.
        await DropAsync("Notes", "Budget", "after");
        await Expect(Rows(page, "Trip documents")).ToHaveTextAsync(["Maps", "Budget", "Notes", "Packing list"]);

        await DropAsync("Notes", "Maps", "inside");
        await Expect(Rows(page, "Trip documents")).ToHaveTextAsync(["Maps", "Ridge map", "Notes", "Budget",
            "Packing list"]);
        await Expect(grid.Row("Notes")).ToHaveAttributeAsync("aria-level", "2");

        async Task DropAsync(string row, string onto, string drop)
        {
            await Expect(page.GetByRole(AriaRole.Treegrid, new() { Name = "Trip documents" })
                .Locator("xpath=ancestor::*[@data-part='grid'][1]")).ToHaveAttributeAsync("data-ready", "");
            await grid.Row(onto).EvaluateAsync("row => row.scrollIntoView({ block: 'center' })");
            var from = (await Handle(page, row, "Trip documents").BoundingBoxAsync())!;
            var to = (await grid.Row(onto).BoundingBoxAsync())!;
            var x = from.X + from.Width / 2;
            await page.Mouse.MoveAsync(x, from.Y + from.Height / 2);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x, to.Y + to.Height * 0.6f, new() { Steps = 10 });
            await Expect(grid.Row(onto)).ToHaveAttributeAsync("data-drop", drop);
            await page.Mouse.UpAsync();
        }
    }

    // The rows' first cells, in order.
    private static ILocator Rows(IPage page, string grid) =>
        page.GetByRole(AriaRole.Treegrid, new() { Name = grid, Exact = true }).Locator("tbody td[data-column=Name]");

    private static ILocator Said(IPage page) => page.Locator("[data-part=announcer] [role=status] p").Last;

    private static ILocator Handle(IPage page, string row, string grid = "Folders") =>
        page.GetByRole(AriaRole.Treegrid, new() { Name = grid, Exact = true })
            .GetByRole(AriaRole.Button, new() { Name = $"Move {row}", Exact = true });

    private async Task<IPage> OpenReadyAsync(string browser)
    {
        var page = await OpenAsync(browser, "/tree-grid-move");
        await Expect(page.Locator("[data-part=grid]")).ToHaveCountAsync(2);
        await Expect(page.Locator("[data-part=grid]:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }
}
