using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The data grid, charts, dock manager, rich text editor, scheduler and tabs link stylesheets of their own, which a
// page loads only when it shows one of them.
public partial class StylesheetLinkBrowserTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private readonly List<string> _requested = [];

    // A routed request skips the browser's cache, so a test of a link changing hands, where the file is cached, turns
    // the delay off.
    private bool _slowStylesheets = true;

    // Each component's own stylesheet arrives late, so that a frame painting a component without it would be seen. The
    // page notes each frame in which a component shows while a rule from its stylesheet is missing, and, once asked,
    // each frame in which a tabs component is hidden while its stylesheet is missing.
    protected override async Task PreparePageAsync(IPage page)
    {
        page.Request += (_, request) =>
        {
            lock (_requested)
            {
                _requested.Add(request.Url);
            }
        };
        if (_slowStylesheets)
        {
            await page.RouteAsync(OwnStylesheet(), async route =>
            {
                await Task.Delay(500);
                await route.ContinueAsync();
            });
        }

        await page.AddInitScriptAsync("""
            window.unstyledFrames = [];
            const checks = [['.tb-data-grid', '.tb-data-grid__scroll', 'position', 'relative'],
                ['.tb-tabs', '.tb-tabs__list', 'display', 'flex'], ['.tb-chart', null, 'display', 'grid']];
            const look = () => {
                for (const [root, part, name, value] of checks) {
                    for (const element of document.querySelectorAll(root)) {
                        const styled = part ? element.querySelector(part) : element;
                        const shown = getComputedStyle(element).opacity !== '0';
                        if (styled && shown && getComputedStyle(styled)[name] !== value) {
                            unstyledFrames.push(root);
                        }
                    }
                }

                requestAnimationFrame(look);
            };
            requestAnimationFrame(look);
            window.hiddenFrames = [];
            window.watchHidden = () => {
                const watch = () => {
                    for (const element of document.querySelectorAll('.tb-tabs')) {
                        if (getComputedStyle(element).opacity === '0') {
                            hiddenFrames.push(element.querySelector('[role=tablist]')?.getAttribute('aria-label'));
                        }
                    }

                    requestAnimationFrame(watch);
                };
                requestAnimationFrame(watch);
            };
            """);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldStyleEachComponentBeforeItShows_WhenAStaticPageLoads(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-stylesheets");

        await Expect(page.Locator(".tb-data-grid").Last).ToHaveCSSAsync("opacity", "1");
        await Expect(page.Locator(".tb-tabs")).ToHaveCSSAsync("opacity", "1");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => unstyledFrames"));
        // Each static component links its own, and the browser fetches the file once.
        var links = await LinksAsync(page, "data-grid", "tabs");
        Assert.Equal([2, 1], links);
    }

    // The island's tabs prerender first, in the same request as the page's static tabs.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldKeepAStaticComponentStyled_WhenAnIslandsComponentIsRemoved(string browser)
    {
        _slowStylesheets = false;
        var page = await OpenStaticAsync(browser, "/static-stylesheets-island");
        await page.GetByTestId("island").And(page.Locator("[data-ready]")).WaitForAsync();

        var hidden = await HiddenFramesAsync(page, "Remove the island's tabs", "Island");

        Assert.Empty(hidden);
        var notes = page.Locator(".tb-tabs").Filter(new() { Has = page.GetByRole(AriaRole.Tablist) });
        await Expect(notes).ToHaveCSSAsync("opacity", "1");
        await Expect(notes.Locator(".tb-tabs__list")).ToHaveCSSAsync("display", "flex");
    }

    // The tabs in the dock panel came before the last ones, so they take the link over once the first tabs go.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldKeepTheOtherComponentsShown_WhenTheOneThatLinkedItGoes(string browser)
    {
        Assert.SkipWhen(Popped, "Its dock panel would open in a window of its own.");
        _slowStylesheets = false;
        var page = await OpenAsync(browser, "/stylesheets-popped");
        await page.Tb().Button("Show the last tabs").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Tablist, new() { Name = "Last" })).ToBeVisibleAsync();

        var hidden = await HiddenFramesAsync(page, "Remove the first tabs", "First");

        Assert.Empty(hidden);
        var links = await LinksAsync(page, "tabs");
        Assert.Equal([1], links);
        // The link the next tabs added has loaded by now, and the head already kept a copy of the file.
        Assert.Equal(1, await page.Locator("head link[data-tb-stylesheet][href*='/tabs.']").CountAsync());
        await Expect(page.Locator(".tb-tabs").Last).ToHaveCSSAsync("opacity", "1");
    }

    // An enhanced navigation keeps the page's script, which keeps one copy of the tabs' stylesheet in the head. The
    // navigation drops what the new page's head doesn't have, so the page without tabs holds no copy.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldKeepOneCopyInTheHead_WhenEnhancedNavigationLeavesAndComesBack(string browser)
    {
        _slowStylesheets = false;
        var page = await OpenStaticAsync(browser, "/static-stylesheets");
        var copies = page.Locator("head link[data-tb-stylesheet][href*='/tabs.']");
        await Expect(copies).ToHaveCountAsync(1);
        await page.EvaluateAsync("() => window.samePage = true");

        await page.GetByRole(AriaRole.Link, new() { Name = "Leave the tabs" }).ClickAsync();
        await Expect(page.GetByText("No tabs here.")).ToBeVisibleAsync();
        var away = await copies.CountAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to the tabs" }).ClickAsync();
        await Expect(page.Locator(".tb-tabs")).ToHaveCSSAsync("opacity", "1");
        // The tabs' new link has loaded, so any copy it was to add is in the head.
        await page.WaitForTimeoutAsync(500);

        Assert.True(await page.EvaluateAsync<bool>("() => window.samePage === true"));
        Assert.Equal((0, 1), (away, await copies.CountAsync()));
    }

    // The tabs in the panel came before the last ones, so they take the link over once the first tabs go, in the
    // panel's own window.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldKeepThePagesComponentsStyled_WhenThePanelHoldingTheLinkShowsInAWindow(
        string browser)
    {
        Assert.SkipWhen(Popped, "It opens a panel's window of its own.");
        _slowStylesheets = false;
        var page = await OpenAsync(browser, "/stylesheets-popped");
        await page.Tb().Button("Show the last tabs").ClickAsync();
        var window = await page.RunAndWaitForPopupAsync(() =>
            page.Tb().Dock("Workbench").ChooseFromTabMenuAsync("Notes", "Open in new window"));
        await window.Locator("[data-part=panel][data-popped]").WaitForAsync();

        var hidden = await HiddenFramesAsync(page, "Remove the first tabs", "First");

        Assert.Empty(hidden);
        var last = page.Locator(".tb-tabs")
            .Filter(new() { Has = page.GetByRole(AriaRole.Tablist, new() { Name = "Last" }) });
        await Expect(last).ToHaveCSSAsync("opacity", "1");
        await Expect(window.Locator(".tb-tabs")).ToHaveCSSAsync("opacity", "1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldKeepEachComponentStyled_WhenThePageBecomesInteractive(string browser)
    {
        Assert.SkipWhen(Popped, "It watches the page that loads, and the panel's window loads none.");
        var page = await OpenAsync(browser, "/stylesheets");

        await Expect(page.Locator(".tb-data-grid").Last).ToHaveCSSAsync("opacity", "1");
        await Expect(page.Locator(".tb-tabs")).ToHaveCSSAsync("opacity", "1");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => unstyledFrames"));
        var links = await LinksAsync(page, "data-grid", "tabs");
        Assert.Equal([1, 1], links);
    }

    // The chart's stylesheet still arrives late, so the chart is hidden until it applies.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StylesheetLink_ShouldStyleAComponent_WhenItFirstShowsOnAnInteractivePage(string browser)
    {
        Assert.SkipWhen(Popped, "It watches the page that loads, and the panel's window loads none.");
        var page = await OpenAsync(browser, "/stylesheets");

        await page.Tb().Button("Show the chart").ClickAsync();

        await Expect(page.Locator(".tb-chart")).ToHaveCSSAsync("display", "grid");
        await Expect(page.Locator(".tb-chart")).ToHaveCSSAsync("opacity", "1");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => unstyledFrames"));
        var links = await LinksAsync(page, "chart");
        Assert.Equal([1], links);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Page_ShouldLoadNoComponentsOwnStylesheet_WhenItShowsNoneOfThoseComponents(string browser)
    {
        Assert.SkipWhen(Popped, "The page that holds the panel shows a dock manager, which loads its stylesheet.");
        var page = await OpenAsync(browser, "/tokens");

        await Expect(page.GetByTestId("probe")).ToBeVisibleAsync();
        lock (_requested)
        {
            Assert.Contains(_requested,
                url => url.Contains("/_content/Trailblazor/trailblazor.", StringComparison.Ordinal));
            Assert.DoesNotContain(_requested, url => OwnStylesheet().IsMatch(url));
        }
    }

    // Clicks the button that removes the tabs named so, and gives the names of the tabs left hidden in each frame from
    // then until a second after they've gone.
    private static async Task<string[]> HiddenFramesAsync(IPage page, string button, string removed)
    {
        await page.EvaluateAsync("() => watchHidden()");
        await page.Tb().Button(button).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Tablist, new() { Name = removed })).ToHaveCountAsync(0);
        await page.WaitForTimeoutAsync(1000);
        return await page.EvaluateAsync<string[]>("() => hiddenFrames");
    }

    private static async Task<int[]> LinksAsync(IPage page, params string[] names) => await Task.WhenAll(
        names.Select(name => page.Locator($"body link[href*='/{name}.']").CountAsync()));

    [GeneratedRegex(@"/_content/Trailblazor/(chart|data-grid|dock-manager|rich-text-editor|scheduler|tabs)"
        + @"(\.[a-z0-9]+)?\.css$")]
    private static partial Regex OwnStylesheet();
}
