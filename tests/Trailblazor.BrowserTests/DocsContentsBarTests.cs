namespace Trailblazor.BrowserTests;

// The bar that holds a long page's contents on a narrow screen of the published docs site.
public class DocsContentsBarTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldOpenAtTheCurrentSectionsLink_WhenALongPageIsOpenedAtASection(string browser)
    {
        var page = await OpenDocsAsync(browser, "components/data-grid#labels",
            new() { ViewportSize = new() { Width = 390, Height = 844 } }, everyDemo: false);
        var current = page.Locator(".docs-article__panel a[aria-current]");
        await Expect(current).ToHaveAttributeAsync("data-target", "labels");

        await page.Locator(".docs-article__folded > summary").ClickAsync();

        await Expect(current).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldKeepTheFocusedLinkAndThePageInPlace_WhenTabbedBackward(string browser)
    {
        Assert.SkipWhen(browser == "webkit", "WebKit, as Safari does by default, leaves links out of Tab.");
        var page = await OpenDocsAsync(browser, "components/tree-view",
            new() { ViewportSize = new() { Width = 390, Height = 844 } }, everyDemo: false);
        var links = page.Locator(".docs-article__panel nav").GetByRole(AriaRole.Link);
        var section = page.Locator("#many-rows");
        await section.EvaluateAsync("section => section.scrollIntoView()");
        await page.Locator(".docs-article__folded > summary").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await links.Last.FocusAsync();
        var top = await section.EvaluateAsync<double>("section => section.getBoundingClientRect().top");

        for (var index = await links.CountAsync() - 2; index >= 0; index--)
        {
            await page.Keyboard.PressAsync("Shift+Tab");
            await Expect(links.Nth(index)).ToBeFocusedAsync();
            await Expect(links.Nth(index)).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        Assert.Equal(top, await section.EvaluateAsync<double>("section => section.getBoundingClientRect().top"), 2.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldCloseAndTakeFocusBack_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/telemetry",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        var bar = page.Locator(".docs-article__folded > summary");
        await bar.ClickAsync();
        await contents.GetByRole(AriaRole.Link).First.FocusAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(contents).ToBeHiddenAsync();
        await Expect(bar).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ContentsBar_ShouldClose_WhenThePageIsPressedBesideIt(string browser)
    {
        var page = await OpenDocsAsync(browser, "guides/telemetry",
            new() { ViewportSize = new() { Width = 390, Height = 844 } });
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "On this page" });
        await page.Locator(".docs-article__folded > summary").ClickAsync();
        await Expect(contents).ToBeVisibleAsync();

        // A drag that starts in the contents, as over some of their text, isn't a press on the page.
        var panel = (await page.Locator(".docs-article__panel").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(panel.X + 4, panel.Y + 10);
        await page.Mouse.DownAsync();
        await page.Locator("h1").HoverAsync();
        await page.Mouse.UpAsync();
        await Expect(contents).ToBeVisibleAsync();

        await page.Locator("h1").ClickAsync();

        await Expect(contents).ToBeHiddenAsync();
    }
}
