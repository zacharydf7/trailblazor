namespace Trailblazor.BrowserTests;

// Focus that an app asks for with ScrollToAsync, which arrives once a script or the item has loaded.
public class AskedFocusTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string TreeScript = "**/tree-view.*js";
    private const string ListScript = "**/virtual-list.*js";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldLeaveFocusInTheFieldTheUserWentTo_WhenItWasAskedTwiceBeforeItsScriptArrives(
        string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, TreeScript, "Go to South");
        await AskAsync(page, "Go to South", ask: 2);
        await page.GetByLabel("Notes").ClickAsync();

        script.SetResult();

        await ExpectEndedAsync(page, asks: 2);
        await Expect(page.GetByLabel("Notes")).ToBeFocusedAsync();
    }

    // A screen reader's click comes without a press or a key.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldLeaveFocusInTheMenuAScreenReaderOpened_WhenItsScriptArrivesLater(string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, TreeScript, "Go to South");
        await page.GetByRole(AriaRole.Button, new() { Name = "Options" }).DispatchEventAsync("click");
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Print" })).ToBeFocusedAsync();

        script.SetResult();

        await ExpectEndedAsync(page);
        await Expect(page.GetByRole(AriaRole.Menuitem, new() { Name = "Print" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldLeaveFocusInTheItemsFieldTheUserWentTo_WhenItsScriptArrivesLater(
        string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, ListScript, "Go to Post 4");
        await page.GetByLabel("Reply to Post 1", new() { Exact = true }).ClickAsync();

        script.SetResult();

        await ExpectEndedAsync(page);
        await Expect(page.GetByLabel("Reply to Post 1", new() { Exact = true })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldLeaveFocusInTheIframeTheUserWentTo_WhenItsScriptArrivesLater(string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, ListScript, "Go to Post 4");
        await page.FrameLocator("iframe").GetByLabel("Search the map").ClickAsync();

        script.SetResult();

        await ExpectEndedAsync(page);
        await Expect(page.GetByTitle("Map")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldMoveOnFromTheItemTheUserWentTo_WhenItsScriptArrivesLater(string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, ListScript, "Go to Post 4");
        await Item(page, "Post 1").GetByText("Post 1").ClickAsync();
        await Expect(Item(page, "Post 1")).ToBeFocusedAsync();

        script.SetResult();

        await ExpectEndedAsync(page);
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Item(page, "Post 2")).ToBeFocusedAsync();
    }

    // Blazor's FocusOnNavigate puts focus on the page's heading after a navigation.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tree_ShouldFocusTheRow_WhenFocusWentToThePagesHeadingMeanwhile(string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, TreeScript, "Go to South");
        await page.GetByRole(AriaRole.Heading, new() { Name = "Places and posts" }).FocusAsync();

        script.SetResult();

        await Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "South" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldFocusTheItem_WhenTheUserStaysOnTheButtonThatAsked(string browser)
    {
        var (page, script) = await AskWithAScriptHeldAsync(browser, ListScript, "Go to Post 4");

        script.SetResult();

        await Expect(Item(page, "Post 4")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldFocusTheItem_WhenTheDialogThatAskedClosesAndGivesFocusBack(string browser)
    {
        var page = await OpenWithEntriesAsync(browser);
        await PressAsync(page, "Find an entry");

        await PressAsync(page, "Choose Entry 201");

        await Expect(Item(page, "Entry 201")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldLeaveFocusOnTheControlTheUserWentTo_WhenTheItemLoadsSlowly(string browser)
    {
        var page = await OpenWithEntriesAsync(browser);
        await AskAsync(page, "Go to Entry 201");

        await PressAsync(page, "Load entries");

        await ExpectEndedAsync(page);
        await Expect(Item(page, "Entry 201")).ToBeInViewportAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Load entries" })).ToBeFocusedAsync();
    }

    private async Task<IPage> OpenWithEntriesAsync(string browser)
    {
        var page = await OpenAsync(browser, "/asked-focus");
        var entries = page.GetByRole(AriaRole.Feed, new() { Name = "Entries" });
        await Expect(entries).ToHaveAttributeAsync("data-count", "300");
        await Expect(entries).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private async Task<(IPage Page, TaskCompletionSource Script)> AskWithAScriptHeldAsync(string browser,
        string script, string button)
    {
        var (page, held) = await OpenWithAScriptHeldAsync(browser, "/asked-focus", script);
        await AskAsync(page, button);
        return (page, held);
    }

    private static async Task AskAsync(IPage page, string button, int ask = 1)
    {
        await PressAsync(page, button);
        await Expect(page.GetByLabel("Ask")).ToHaveTextAsync($"Asked {ask}");
    }

    // A key, since a click leaves a button without focus in WebKit.
    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button }).PressAsync("Enter");

    private static Task ExpectEndedAsync(IPage page, int asks = 1) =>
        Expect(page.GetByLabel("Ask")).ToHaveTextAsync($"Ended {asks}");

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Article, new() { Name = name, Exact = true });
}
