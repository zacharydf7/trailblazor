using System.Diagnostics;

namespace Trailblazor.BrowserTests;

// How a large docs page appears: its demos mount as they near the view, and a progress bar covers the wait.
public class DocsPageLoadTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // CONTRIBUTING's Component pages section has the times this allows for.
    private const double MostOfEveryDemosTime = 0.5;

    private const string Waiting = ".docs-example__demo[data-waiting]";

    // Mounting every demo on the data grid page at once is the slow case this class is about.
    private static readonly LocatorAssertionsToHaveCountOptions EveryDemoMounted = new() { Timeout = 30_000 };

    // Notes each time the progress bar starts and stops, as the page's root element gains and loses its mark.
    private const string RecordProgress = """
        () => {
            window.progress = [];
            new MutationObserver(() => window.progress.push('loading' in document.documentElement.dataset))
                .observe(document.documentElement, { attributes: true, attributeFilter: ['data-loading'] });
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DataGridPage_ShouldShowItsFirstSectionInHalfTheTimeEveryDemoTakes_WhenReachedFromTheNav(
        string browser)
    {
        var shown = await TimeDataGridPageAsync(browser, everyDemo: false);
        var withEveryDemo = await TimeDataGridPageAsync(browser, everyDemo: true);

        TestContext.Current.TestOutputHelper?.WriteLine($"{browser}: the data grid page took "
            + $"{shown.TotalMilliseconds:N0} ms to show, and {withEveryDemo.TotalMilliseconds:N0} ms with every demo.");
        Assert.True(shown < withEveryDemo * MostOfEveryDemosTime, $"The data grid page took {shown.TotalSeconds:N1} "
            + $"seconds, not under half the {withEveryDemo.TotalSeconds:N1} it took with every demo mounted.");
    }

    // From a click on the page's nav link until its first demo shows, in a browser context of its own.
    private async Task<TimeSpan> TimeDataGridPageAsync(string browser, bool everyDemo)
    {
        var page = await OpenDocsAsync(browser, "components/button", everyDemo: false);
        if (everyDemo)
        {
            await ShowEveryDemoAsync(page);
        }

        var link = page.Locator("#docs-nav").GetByRole(AriaRole.Link, new() { Name = "Data grid", Exact = true });
        var demo = page.GetByRole(AriaRole.Table, new() { Name = "Try this grid" });

        var shown = Stopwatch.StartNew();
        await link.ClickAsync();
        await Expect(page.Locator(".docs-main h1")).ToHaveTextAsync("Data grid");
        await Expect(demo).ToBeVisibleAsync(new() { Timeout = 30_000 });
        return shown.Elapsed;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldMountADemoAndKeepIt_WhenItIsScrolledTo(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid", everyDemo: false);
        var first = page.Locator(".docs-example__demo").First;
        var last = page.Locator(".docs-example__demo").Last;
        await Expect(first).Not.ToHaveAttributeAsync("data-waiting", "");
        await Expect(last).ToHaveAttributeAsync("data-waiting", "");

        await last.ScrollIntoViewIfNeededAsync();

        await Expect(last).Not.ToHaveAttributeAsync("data-waiting", "");
        await Expect(last.Locator(":scope > *").First).ToBeVisibleAsync();
        await Expect(first).Not.ToHaveAttributeAsync("data-waiting", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldShowTheLinkedSectionWithItsDemoInView_WhenOpenedAtIt(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid#labels", everyDemo: false);

        // Built-in text is the page's last section.
        var demo = page.Locator(".docs-example__demo").Last;
        await Expect(demo).Not.ToHaveAttributeAsync("data-waiting", "");
        await Expect(demo).ToBeInViewportAsync();
        await Expect(page.Locator(Waiting).First).ToBeAttachedAsync();
    }

    // The page has settled once no frame in or near the view is waiting to mount and the heading has stayed put for
    // longer than scrolling takes to rest.
    private static Task SettleAsync(IPage page, string section) => page.WaitForFunctionAsync("""
        id => {
            const waiting = [...document.querySelectorAll('.docs-example__demo[data-waiting]')].some(demo => {
                const frame = demo.closest('.docs-example').getBoundingClientRect();
                return frame.bottom >= 0 && frame.top <= 2 * innerHeight;
            });
            const top = document.getElementById(id).getBoundingClientRect().top;
            if (waiting || top !== window.headingTop) {
                window.headingTop = top;
                window.headingSince = performance.now();
            }

            return performance.now() - window.headingSince > 500;
        }
        """, section);

    // How far the section's heading is from where a same-page link puts it.
    private static Task<double> OffsetFromTheLinkAsync(IPage page, string section) => page.EvaluateAsync<double>("""
        id => {
            const heading = document.getElementById(id);
            return heading.getBoundingClientRect().top
                - parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop)
                - parseFloat(getComputedStyle(heading).scrollMarginBlockStart);
        }
        """, section);

    // The data grid's page is the longest, and both its section and the link page's have demos above them still to
    // mount. The guide has no demos, only headings whose font arrives late.
    public static TheoryData<string, string, string> DeepLinks => new(
        from browser in AllBrowsers.Names
        from link in new[] { ("components/data-grid", "labels"), ("components/link", "moving-focus"),
            ("guides/telemetry", "log-events") }
        select (browser, link.Item1, link.Item2));

    [Theory, MemberData(nameof(DeepLinks))]
    public async Task DeepLink_ShouldLeaveTheSectionsHeadingJustBelowTheHeader_WhenThePageHasSettled(string browser,
        string path, string section)
    {
        var page = await OpenDocsAsync(browser, $"{path}#{section}", everyDemo: false);

        await SettleAsync(page, section);

        Assert.InRange(await OffsetFromTheLinkAsync(page, section), -2, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DeepLink_ShouldLetTheSectionGo_WhenThePageIsScrolledWithoutInput(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid#labels", everyDemo: false);
        await SettleAsync(page, "labels");

        // Upward, so the demos that come into view mount and change size above the section.
        await page.EvaluateAsync("() => scrollBy(0, -600)");

        await SettleAsync(page, "labels");
        Assert.InRange(await OffsetFromTheLinkAsync(page, "labels"), 550, 650);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RailLink_ShouldLeaveTheSectionsHeadingJustBelowTheHeader_WhenThePageHasSettled(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid", everyDemo: false);
        await Expect(page.Locator(".docs-example__demo").First).Not.ToHaveAttributeAsync("data-waiting", "");

        await page.Locator(".docs-article__rail").GetByRole(AriaRole.Link, new() { Name = "States and built-in text" })
            .ClickAsync();

        await SettleAsync(page, "states-and-text");
        Assert.InRange(await OffsetFromTheLinkAsync(page, "states-and-text"), -2, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RailLink_ShouldLeaveThePageWhereTheReaderTookIt_WhenTheWheelTurnsDuringItsScroll(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid", everyDemo: false);
        await Expect(page.Locator(".docs-example__demo").First).Not.ToHaveAttributeAsync("data-waiting", "");
        var main = (await page.Locator(".docs-main").BoundingBoxAsync())!;

        await page.Locator(".docs-article__rail").GetByRole(AriaRole.Link, new() { Name = "States and built-in text" })
            .ClickAsync();
        await page.Mouse.MoveAsync(main.X + main.Width / 2, 400);
        await page.Mouse.WheelAsync(0, -600);

        await SettleAsync(page, "states-and-text");
        Assert.True(Math.Abs(await OffsetFromTheLinkAsync(page, "states-and-text")) > 2,
            "The page should stay where the wheel took it, not go back to the linked section.");
    }

    // A guide has no demos to start the hold, so this checks that a rail link's own scroll does.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RailLink_ShouldLeaveThePageWhereTheReaderTookIt_WhenAGuideIsScrolledWithoutInputThenResized(
        string browser)
    {
        // Wide enough that the resize keeps the same layout, so only going back to the section could move the page.
        var page = await OpenDocsAsync(browser, "guides/telemetry",
            new() { ViewportSize = new() { Width = 1500, Height = 720 } }, everyDemo: false);
        await page.Locator(".docs-article__rail").GetByRole(AriaRole.Link, new() { Name = "Log events" }).ClickAsync();
        await SettleAsync(page, "log-events");

        await page.EvaluateAsync("() => scrollBy(0, -600)");
        await SettleAsync(page, "log-events");
        await page.SetViewportSizeAsync(page.ViewportSize!.Width - 100, page.ViewportSize.Height);

        await SettleAsync(page, "log-events");
        Assert.True(Math.Abs(await OffsetFromTheLinkAsync(page, "log-events")) > 100,
            "The resize should leave the page where the reader took it, not go back to the linked section.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldMountEveryDemo_WhenAboutToPrint(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid", everyDemo: false);
        // The script that hears the print also mounts the demos in view, so once one has mounted, the script has loaded.
        await Expect(page.Locator(".docs-example__demo:not([data-waiting])").First).ToBeAttachedAsync();
        await Expect(page.Locator(Waiting).First).ToBeAttachedAsync();

        await page.EvaluateAsync("() => window.dispatchEvent(new Event('beforeprint'))");

        await Expect(page.Locator(Waiting)).ToHaveCountAsync(0, EveryDemoMounted);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ProgressBar_ShouldShowUntilTheNextPageAppears_WhenALinkOpensAnotherPage(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button", everyDemo: false);
        await page.EvaluateAsync(RecordProgress);

        await page.Locator("#docs-nav").GetByRole(AriaRole.Link, new() { Name = "Data grid", Exact = true })
            .ClickAsync();

        await Expect(page.Locator(".docs-main h1")).ToHaveTextAsync("Data grid");
        await page.WaitForFunctionAsync("() => !('loading' in document.documentElement.dataset)");
        var progress = await page.EvaluateAsync<bool[]>("() => window.progress");
        Assert.Equal([true, false], progress);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ProgressBar_ShouldStayHidden_WhenALinkGoesToASectionOfThePage(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/button", everyDemo: false);
        await page.EvaluateAsync(RecordProgress);

        await page.Locator(".docs-article__rail").GetByRole(AriaRole.Link, new() { Name = "Accessibility" })
            .ClickAsync();

        await Expect(page.Locator("#accessibility")).ToBeInViewportAsync();
        Assert.Empty(await page.EvaluateAsync<bool[]>("() => window.progress"));
    }
}
