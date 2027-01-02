using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class VirtualListTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Reports(IPage page) => page.GetByRole(AriaRole.Feed, new() { Name = "Trail reports" });

    // Records each moment a feed holds no article without being busy, which isn't valid for a feed.
    private const string WatchForEmptyFeeds = """
        () => {
            window.emptyFeeds = [];
            new MutationObserver(() => {
                for (const feed of document.querySelectorAll('[role=feed]:not([aria-busy=true])')) {
                    if (!feed.querySelector('article')) {
                        window.emptyFeeds.push(feed.getAttribute('aria-label'));
                    }
                }
            }).observe(document.body, { childList: true, subtree: true, attributes: true });
        }
        """;

    private static ILocator Report(IPage page, int number) =>
        Reports(page).GetByRole(AriaRole.Article, new() { Name = $"Report {number}: Trail {number % 40 + 1}" });

    // The lists' keys work once their script has attached, which data-ready marks.
    private async Task<IPage> OpenListsAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/virtual-list");
        await Expect(page.Locator("[role=feed]:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldBeBusyUntilItsFirstItemsAreDrawn_WhenThePageTurnsInteractive(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/examples/virtual-list");
        await Expect(Report(page, 1)).ToBeVisibleAsync();
        await page.EvaluateAsync(WatchForEmptyFeeds);

        held.SetResult();

        await page.Locator("main[data-interactive]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
        await Expect(page.Locator("[role=feed]:not([data-ready])")).ToHaveCountAsync(0);
        await Expect(Report(page, 1)).ToBeVisibleAsync();
        await Expect(Reports(page)).ToHaveAttributeAsync("aria-busy", "false");
        // The sightings come from a provider, whose first load ends a moment later.
        var sightings = page.GetByRole(AriaRole.Feed, new() { Name = "Wildlife sightings" });
        await Expect(sightings.GetByRole(AriaRole.Article).First).ToBeVisibleAsync();
        await Expect(sightings).ToHaveAttributeAsync("aria-busy", "false");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => window.emptyFeeds"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Feed_ShouldBeBusyUntilTheItemsItJumpedToAreDrawn_WhenAProviderLoadsThem(string browser)
    {
        var page = await OpenListsAsync(browser);
        var sightings = page.GetByRole(AriaRole.Feed, new() { Name = "Wildlife sightings" });
        await Expect(sightings.GetByRole(AriaRole.Article).First).ToBeVisibleAsync();
        await Expect(sightings).ToHaveAttributeAsync("aria-busy", "false");
        await page.EvaluateAsync(WatchForEmptyFeeds);

        await page.GetByRole(AriaRole.Button, new() { Name = "Go to sighting 751" }).ClickAsync();

        await Expect(sightings.GetByRole(AriaRole.Article).Filter(new() { HasText = "Sighting 751:" }))
            .ToBeFocusedAsync();
        await Expect(sightings).ToHaveAttributeAsync("aria-busy", "false");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => window.emptyFeeds"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldMoveBetweenItemsOfAnyHeight_WhenPageDownAndPageUpArePressed(string browser)
    {
        var page = await OpenListsAsync(browser);
        await Report(page, 1).FocusAsync();

        for (var i = 0; i < 12; i++)
        {
            await page.Keyboard.PressAsync("PageDown");
        }

        await Expect(Report(page, 13)).ToBeFocusedAsync();
        await Expect(Report(page, 13)).ToBeInViewportAsync();
        await Expect(Report(page, 13)).ToHaveAttributeAsync("aria-posinset", "13");
        await page.Keyboard.PressAsync("PageUp");
        await Expect(Report(page, 12)).ToBeFocusedAsync();
        await Expect(Reports(page).Locator("[tabindex='0']")).ToHaveCountAsync(1);
        await Expect(Report(page, 12)).ToHaveAttributeAsync("tabindex", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldLeaveTheFeed_WhenCtrlEndOrCtrlHomeIsPressed(string browser)
    {
        var page = await OpenListsAsync(browser);
        var goTo = page.GetByRole(AriaRole.Button, new() { Name = "Go to sighting 751" });
        var sightings = page.GetByRole(AriaRole.Feed, new() { Name = "Wildlife sightings" });
        await Report(page, 3).FocusAsync();

        await page.Keyboard.PressAsync("Control+End");
        await Expect(page.GetByLabel("Find sightings")).ToBeFocusedAsync();
        await sightings.GetByRole(AriaRole.Article).First.FocusAsync();
        await page.Keyboard.PressAsync("Control+Home");

        await Expect(goTo).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InitialIndex_ShouldShowTheListFirstWithThatItemAtTheTop_WhenSet(string browser)
    {
        var page = await OpenAsync(browser, "/examples/virtual-list");
        var list = page.GetByRole(AriaRole.Feed, new() { Name = "Report inbox" });
        var item = list.Locator(":scope > [data-part=item][data-index='120']");

        await Expect(list).Not.ToHaveAttributeAsync("data-positioning", "");

        var prerendered = await (await page.APIRequest.GetAsync(page.Url)).TextAsync();
        Assert.Contains("data-positioning", Regex.Match(prerendered, "<div[^>]*\"Report inbox\"[^>]*>").Value);
        Assert.Equal(0, await page.EvaluateAsync<double>("() => window.scrollY"));
        await list.ScrollIntoViewIfNeededAsync();
        await Expect(item).ToBeInViewportAsync();
        Assert.Equal(0, await list.Locator(":scope > [data-part=item][data-index='0']").CountAsync());
        var gap = await item.EvaluateAsync<double>(
            "item => item.getBoundingClientRect().top - item.parentElement.getBoundingClientRect().top");
        Assert.InRange(gap, -2, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InitialIndex_ShouldWaitForTheProvidersCount_WhenTheListHasAProvider(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list-opening");
        var list = page.GetByRole(AriaRole.Feed, new() { Name = "Sightings" });

        await Expect(list).Not.ToHaveAttributeAsync("data-positioning", "", new() { Timeout = 10_000 });

        var item = list.Locator(":scope > [data-part=item][data-index='150']");
        await Expect(item).ToBeInViewportAsync();
        var gap = await item.EvaluateAsync<double>(
            "item => item.getBoundingClientRect().top - item.parentElement.getBoundingClientRect().top");
        Assert.InRange(gap, -2, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InitialIndex_ShouldShowTheEmptyContentWithoutWaiting_WhenTheProviderHasNoItems(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list-opening");

        // Well inside the 5 seconds the list would otherwise wait for a count.
        await Expect(page.GetByText("No tickets")).ToBeVisibleAsync(new() { Timeout = 2_500 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToAsync_ShouldWaitForTheScriptAndScroll_WhenCalledInTheFirstRender(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list-opening");
        var list = page.GetByRole(AriaRole.Feed, new() { Name = "Posts" });

        await Expect(page.Locator("output[aria-label=Scroll]")).ToHaveTextAsync("Scrolled");

        await Expect(list.Locator(":scope > [data-part=item][data-index='150']")).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToAsync_ShouldDrawAndFocusAFarItem_WhenCalled(string browser)
    {
        var page = await OpenListsAsync(browser);
        var sightings = page.GetByRole(AriaRole.Feed, new() { Name = "Wildlife sightings" });

        // The list scrolls to an item once the provider has given the total.
        await Expect(sightings).ToHaveAttributeAsync("data-count", "2000");

        await page.GetByRole(AriaRole.Button, new() { Name = "Go to sighting 751" }).ClickAsync();

        var target = sightings.GetByRole(AriaRole.Article).Filter(new() { HasText = "Sighting 751:" });
        await Expect(target).ToBeFocusedAsync();
        await Expect(target).ToBeInViewportAsync();
        await Expect(sightings).ToHaveAttributeAsync("aria-busy", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldKeepTheKeysWorking_WhenTheFocusedItemScrollsOutOfTheList(string browser)
    {
        var page = await OpenListsAsync(browser);
        await Report(page, 2).FocusAsync();

        await Reports(page).EvaluateAsync("feed => feed.scrollTop = 40000");
        await Expect(Report(page, 2)).ToHaveCountAsync(0);
        await Expect(Reports(page)).ToBeFocusedAsync();
        await Reports(page).EvaluateAsync("feed => feed.scrollTop = 0");
        await page.Keyboard.PressAsync("PageDown");

        await Expect(Report(page, 3)).ToBeFocusedAsync();
    }

    // A post that arrives by itself doesn't take focus, so the button is pressed from the script.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldKeepTheReplyAndFocusInTheirPost_WhenAnotherArrivesAbove(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list-changes");
        await Expect(page.GetByRole(AriaRole.Feed)).ToHaveAttributeAsync("data-ready", "");
        ILocator Post(int id) => page.GetByRole(AriaRole.Article, new() { Name = $"Post {id}", Exact = true });
        var reply = Post(2).GetByRole(AriaRole.Textbox);

        await reply.FillAsync("Thanks");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add a post" }).DispatchEventAsync("click");

        await Expect(Post(6)).ToHaveAttributeAsync("data-index", "0");
        await Expect(reply).ToHaveValueAsync("Thanks");
        await Expect(reply).ToBeFocusedAsync();
        await Post(2).FocusAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Add a post" }).DispatchEventAsync("click");
        await Expect(Post(7)).ToHaveAttributeAsync("data-index", "0");
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Post(3)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldFocusTheNextPostOrTheNewLastOne_WhenTheFocusedOneIsRemoved(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list-changes");
        await Expect(page.GetByRole(AriaRole.Feed)).ToHaveAttributeAsync("data-ready", "");
        ILocator Post(int id) => page.GetByRole(AriaRole.Article, new() { Name = $"Post {id}", Exact = true });

        await Post(3).GetByRole(AriaRole.Button, new() { Name = "Remove" }).PressAsync("Enter");
        await Expect(Post(4)).ToBeFocusedAsync();
        await Post(5).GetByRole(AriaRole.Button, new() { Name = "Remove" }).PressAsync("Enter");
        await Expect(Post(4)).ToBeFocusedAsync();
    }

    // Each scroll to the end brings a page more, until a page says no more follow and the entries are counted.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageProvider_ShouldLoadMoreItemsAsTheyScrollIntoView_WhenItDoesntCountThem(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list");
        var log = page.GetByRole(AriaRole.Feed, new() { Name = "Trail log" });
        await Expect(log.Locator("[data-part=item]").First).ToHaveAttributeAsync("aria-setsize", "-1");

        await log.EvaluateAsync("""
            async feed => {
                for (let tries = 0; tries < 40 && !feed.querySelector("[aria-label='Entry 60']"); tries++) {
                    feed.scrollTop = feed.scrollHeight;
                    await new Promise(resolve => setTimeout(resolve, 100));
                }
            }
            """);

        await Expect(log.GetByRole(AriaRole.Article, new() { Name = "Entry 60" }))
            .ToHaveAttributeAsync("aria-setsize", "60");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemAsync_ShouldReachAnItemPastThoseLoaded_WhenThePageProviderHasntSaidWhereTheyEnd(
        string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list");
        var log = page.Tb().VirtualList("Trail log");
        var loaded = await log.CountAsync();

        var item = await log.ItemAsync(loaded);

        await Expect(item).ToHaveAccessibleNameAsync($"Entry {loaded + 1}");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldLeaveTheKeysAndTabStopsOfItsItemsControls_WhenTheyHaveFocus(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list");
        var posts = page.GetByRole(AriaRole.Feed, new() { Name = "Posts" });
        await Expect(posts).ToHaveAttributeAsync("data-ready", "");
        var reply = posts.GetByRole(AriaRole.Textbox, new() { Name = "Reply to Post 2" });
        await reply.FillAsync("Great walk");

        await page.Keyboard.PressAsync("Control+Home");
        await page.Keyboard.PressAsync("PageDown");
        await Expect(reply).ToBeFocusedAsync();
        await posts.GetByRole(AriaRole.Group, new() { Name = "Reaction to Post 2" })
            .GetByRole(AriaRole.Button, new() { Name = "Like", Exact = true }).FocusAsync();
        await page.Keyboard.PressAsync("PageDown");

        await Expect(posts.GetByRole(AriaRole.Article, new() { Name = "Post 3" })).ToBeFocusedAsync();
        await posts.GetByRole(AriaRole.Checkbox, new() { Name = "Mark Post 3 read" }).FocusAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(posts.GetByRole(AriaRole.Article, new() { Name = "Post 4" })).ToBeFocusedAsync();
        await Expect(posts.GetByRole(AriaRole.Group, new() { Name = "Reaction to Post 1", Exact = true })
            .Locator("[tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReadTheCountAndScrollToAFarItem_WhenAProviderGivesTheItems(string browser)
    {
        var page = await OpenAsync(browser, "/examples/virtual-list");
        var sightings = page.Tb().VirtualList("Wildlife sightings");

        var count = await sightings.CountAsync();
        var far = await sightings.ItemAsync(1500);

        Assert.Equal(2000, count);
        await Expect(far).ToContainTextAsync("Sighting 1501:");
        await Expect(far).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldScrollToAnItemByItsText_WhenItIsntDrawnYet(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list");

        var post = await page.Tb().VirtualList("Posts").ItemAsync("mark post 60 read");
        var entry = await page.Tb().VirtualList("Trail log").ItemAsync("Entry 57");
        var before = await page.Tb().VirtualList("Trail log").ItemAsync("Entry 9");

        await Expect(post).ToHaveAccessibleNameAsync("Post 60");
        await Expect(post).ToBeInViewportAsync();
        await Expect(before).ToHaveAccessibleNameAsync("Entry 9");
        await Expect(entry).Not.ToBeAttachedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldSayThatNoItemHasTheText_WhenItReachesTheEndWithoutOne(string browser)
    {
        var page = await OpenAsync(browser, "/virtual-list");

        var missing = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().VirtualList("Trail log").ItemAsync("Entry 61"));

        Assert.Equal("None of the list's 60 items contains \"Entry 61\".", missing.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldCountNoItems_WhenTheListIsEmpty(string browser)
    {
        var page = await OpenAsync(browser, "/examples/virtual-list");

        Assert.Equal(0, await page.Tb().VirtualList("Saved hikes").CountAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReachEveryItemAndRefuseOnePastTheEnd_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-virtual-list");
        var reports = page.Tb().VirtualList("Trail reports");

        var count = await reports.CountAsync();
        var last = await reports.ItemAsync(499);
        var named = await reports.ItemAsync("report 500");
        var past = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => reports.ItemAsync(500));

        Assert.Equal((500, "index"), (count, past.ParamName));
        await Expect(last).ToHaveTextAsync("Report 500");
        await Expect(named).ToHaveTextAsync("Report 500");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldShowEveryItem_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-virtual-list");

        var reports = page.GetByRole(AriaRole.Feed, new() { Name = "Trail reports" });
        await Expect(reports.GetByRole(AriaRole.Article)).ToHaveCountAsync(500);
        await Expect(reports.GetByRole(AriaRole.Article).Last).ToHaveAttributeAsync("aria-setsize", "500");
    }
}
