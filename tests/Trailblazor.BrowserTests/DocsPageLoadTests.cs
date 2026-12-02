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

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ComponentPage_ShouldMountEveryDemo_WhenAboutToPrint(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid", everyDemo: false);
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
        // Reached from the nav: a page opened directly gains a trailing slash in its address, so its first section link
        // would count as another page.
        var page = await OpenDocsAsync(browser, "components/link", everyDemo: false);
        await page.Locator("#docs-nav").GetByRole(AriaRole.Link, new() { Name = "Button", Exact = true }).ClickAsync();
        await Expect(page.Locator(".docs-main h1")).ToHaveTextAsync("Button");
        await page.EvaluateAsync(RecordProgress);

        await page.Locator(".docs-article__rail").GetByRole(AriaRole.Link, new() { Name = "Accessibility" })
            .ClickAsync();

        await Expect(page.Locator("#accessibility")).ToBeInViewportAsync();
        Assert.Empty(await page.EvaluateAsync<bool[]>("() => window.progress"));
    }
}
