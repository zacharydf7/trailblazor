using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TreeVirtualizeTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Atlas = "Trail atlas";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldRenderTheRowsInViewOnly_WhenScrolledThroughTenThousandRows(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var tree = Tree(page);
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        await tree.ScrollIntoViewIfNeededAsync();

        await tree.EvaluateAsync("tree => tree.scrollTop = tree.scrollHeight");

        await Expect(Row(page, "Trail 100.100")).ToBeInViewportAsync();
        Assert.InRange(await tree.Locator("[role=treeitem]").CountAsync(), 10, 60);
        await Expect(Row(page, "Trail 100.100")).ToHaveAttributeAsync("aria-posinset", "100");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldReachRowsThatArentRendered_WhenEndHomeAndTypingMoveFocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        await Expect(Tree(page)).ToHaveAttributeAsync("data-ready", "");
        await Tree(page).ScrollIntoViewIfNeededAsync();
        await Row(page, "Region 1").FocusAsync();

        await page.Keyboard.PressAsync("End");
        await Expect(Row(page, "Trail 100.100")).ToBeFocusedAsync();
        await Expect(Row(page, "Trail 100.100")).ToBeInViewportAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Row(page, "Region 1")).ToBeFocusedAsync();
        // A stopped clock keeps a slow machine's keys within the pause that starts a search over.
        await page.Clock.SetFixedTimeAsync(DateTime.Now);
        await page.Keyboard.TypeAsync("region 50");

        await Expect(Row(page, "Region 50")).ToBeFocusedAsync();
        await Expect(Row(page, "Region 50")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldKeepTheFocusedRowAndMoveOnFromIt_WhenTheTreeIsScrolledAway(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");
        var tree = Tree(page);
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        await tree.ScrollIntoViewIfNeededAsync();
        await Row(page, "Trail 1.2").FocusAsync();

        await tree.EvaluateAsync("tree => tree.scrollTop = tree.scrollHeight");
        await Expect(Row(page, "Trail 100.100")).ToBeAttachedAsync();
        await Expect(Row(page, "Trail 1.2")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Row(page, "Trail 1.3")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Row(page, "Region 1")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeLocator_ShouldFindARowFarBelowItsParent_WhenTheTreeIsVirtualized(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tree-view");

        var row = await page.Tb().Tree(Atlas).ItemAsync("Region 70", "Trail 70.90");
        await row.ClickAsync();

        await Expect(row).ToHaveTextAsync("Trail 70.90");
        await Expect(row).ToHaveAttributeAsync("aria-selected", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldFollowTheScroll_WhenVirtualizeTurnsOnAfterTheTreeAttaches(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Numbers" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Button, new() { Name = "Load" }).ClickAsync();
        await Expect(tree).ToHaveAttributeAsync("data-virtual", "");
        await tree.EvaluateAsync("tree => tree.scrollTop = tree.scrollHeight");

        await Expect(tree.Locator("[role=treeitem][data-text='Number 2000']")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldTakeTheDensitysRowHeight_WhenItHasNoItemSize(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Compact rows" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var row = tree.Locator("[role=treeitem][data-text='Number 1']");
        Assert.Equal(28, await row.EvaluateAsync<double>("row => row.getBoundingClientRect().height"), 0.5);

        await tree.EvaluateAsync("tree => tree.scrollTop = 1000 * 28");

        var far = tree.Locator("[role=treeitem][data-text='Number 1001']");
        await Expect(far).ToBeInViewportAsync();
        var gap = await far.EvaluateAsync<double>(
            "row => row.getBoundingClientRect().top - row.parentElement.getBoundingClientRect().top");
        Assert.InRange(gap, -2, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldRenderOnlyTheRowsNearItsView_WhenItsRowsArriveAfterItAttaches(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        // An empty tree has the group role until it has rows, so it's found by its label.
        var tree = page.Locator(".tb-tree[aria-label='Late rows']");
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Button, new() { Name = "Fetch late rows" }).ClickAsync();

        await Expect(tree.Locator("[role=treeitem][data-text='Number 1']")).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(300);
        // About seven rows show; the tree keeps a few dozen either side, not one row for each pixel of its height.
        Assert.InRange(await tree.Locator("[role=treeitem]").CountAsync(), 7, 60);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldGiveItsRowsTheHeightOfItsSize_WhenScrolledFarDown(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");

        foreach (var (size, height) in new[] { ("Small", 28), ("Medium", 32), ("Large", 40) })
        {
            var tree = page.GetByRole(AriaRole.Tree, new() { Name = $"{size} rows" });
            await Expect(tree).ToHaveAttributeAsync("data-ready", "");
            await tree.ScrollIntoViewIfNeededAsync();
            await tree.EvaluateAsync($"tree => tree.scrollTop = 1000 * {height}");
            var far = tree.Locator("[role=treeitem][data-text='Number 1001']");
            await Expect(far).ToBeInViewportAsync();
            var box = await far.EvaluateAsync<double[]>("""
                row => {
                    const own = row.getBoundingClientRect();
                    return [own.height, own.top - row.parentElement.getBoundingClientRect().top];
                }
                """);
            Assert.Equal(height, box[0], 0.5);
            Assert.InRange(box[1], -2, 2);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeSelect_ShouldMoveARowForEachArrow_WhenTheyArePressedQuickly(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        var field = page.GetByRole(AriaRole.Combobox, new() { NameRegex = new("^Number ") });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        var popup = page.GetByRole(AriaRole.Dialog, new() { Name = "Number", Exact = true });
        var filter = popup.GetByRole(AriaRole.Searchbox);
        await field.ClickAsync();
        await Expect(filter).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        ILocator Number(int number) => popup.Locator($"[role=treeitem][data-text='Number {number}']");
        await Expect(Number(1500)).ToBeFocusedAsync();

        for (var number = 1499; number >= 1480; number--)
        {
            await page.Keyboard.PressAsync("ArrowUp");
            await Expect(Number(number)).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeSelect_ShouldOpenAtItsChoiceBelowTheFilterBox_WhenItWasLeftFurtherDown(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        var field = page.GetByRole(AriaRole.Combobox, new() { NameRegex = new("^Number ") });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        var popup = page.GetByRole(AriaRole.Dialog, new() { Name = "Number", Exact = true });
        var filter = popup.GetByRole(AriaRole.Searchbox);
        var choice = popup.Locator("[role=treeitem][data-text='Number 1500']");
        await field.ClickAsync();
        await Expect(choice).ToBeInViewportAsync(new() { Ratio = 1 });
        await filter.EvaluateAsync("filter => filter.parentElement.scrollTop += 2000");
        await Expect(choice).Not.ToBeInViewportAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(field).Not.ToHaveAttributeAsync("data-open", "");

        await field.ClickAsync();

        await Expect(choice).ToBeInViewportAsync(new() { Ratio = 1 });
        var (box, row) = ((await filter.BoundingBoxAsync())!, (await choice.BoundingBoxAsync())!);
        Assert.True(row.Y >= box.Y + box.Height - 1,
            $"The row at {row.Y} is under the filter box, which ends at {box.Y + box.Height}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeSelect_ShouldStayAtItsChoice_WhenItClosesAndOpensAtOnce(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        var field = page.GetByRole(AriaRole.Combobox, new() { NameRegex = new("^Number ") });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        var popup = page.GetByRole(AriaRole.Dialog, new() { Name = "Number", Exact = true });
        var choice = popup.Locator("[role=treeitem][data-text='Number 1500']");
        await field.ClickAsync();
        await Expect(choice).ToBeInViewportAsync(new() { Ratio = 1 });

        // The browser reports one toggle for both, from open to open, so the app doesn't scroll to the choice again.
        await field.EvaluateAsync("""
            field => {
                document.activeElement.closest('[popover]').hidePopover();
                window.focusMoved = false;
                document.addEventListener('focusin', event => window.focusMoved ||= event.target.type === 'search');
                field.click();
            }
            """);
        await page.WaitForFunctionAsync("() => window.focusMoved");

        await Expect(choice).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TreeSelect_ShouldOpenAtItsChoiceAndReachTheOthers_WhenItsTreeIsVirtualized(string browser)
    {
        var page = await OpenAsync(browser, "/tree-virtualize");
        var field = page.GetByRole(AriaRole.Combobox, new() { NameRegex = new("^Number ") });
        await Expect(field).ToHaveAttributeAsync("data-ready", "");
        await Expect(field).ToHaveTextAsync("Number 1500");
        var tree = page.GetByRole(AriaRole.Dialog, new() { Name = "Number", Exact = true }).GetByRole(AriaRole.Tree);
        ILocator Number(int number) => tree.Locator($"[role=treeitem][data-text='Number {number}']");

        var filter = page.GetByRole(AriaRole.Searchbox, new() { Name = "Filter" });
        // From code, then by its button: the filter box keeps focus and stays above the rows.
        await page.GetByRole(AriaRole.Button, new() { Name = "Open the numbers" }).ClickAsync();
        await Expect(Number(1500)).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(filter).ToBeFocusedAsync();
        await Expect(filter).ToBeInViewportAsync(new() { Ratio = 1 });
        await page.Keyboard.PressAsync("Escape");
        await Expect(tree).ToBeHiddenAsync();

        await field.ClickAsync();
        await Expect(filter).ToBeFocusedAsync();
        await Expect(Number(1500)).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(filter).ToBeInViewportAsync(new() { Ratio = 1 });
        var (box, row) = ((await filter.BoundingBoxAsync())!, (await Number(1500).BoundingBoxAsync())!);
        Assert.True(row.Y >= box.Y + box.Height - 1,
            $"The row at {row.Y} is under the filter box, which ends at {box.Y + box.Height}.");
        Assert.InRange(await tree.GetByRole(AriaRole.Treeitem).CountAsync(), 5, 80);

        await Number(1500).FocusAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Number(2000)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByLabel("Picked")).ToHaveTextAsync("2000");

        await page.Tb().TreeSelect("Number").FilterAsync("1234");
        await Expect(tree.GetByRole(AriaRole.Treeitem)).ToHaveTextAsync(["Number 1234"]);
        await Number(1234).ClickAsync();
        await Expect(page.GetByLabel("Picked")).ToHaveTextAsync("1234");
    }

    private static ILocator Tree(IPage page) => page.GetByRole(AriaRole.Tree, new() { Name = Atlas });

    private static ILocator Row(IPage page, string text) =>
        Tree(page).Locator($"[role=treeitem][data-text='{text}']");
}
