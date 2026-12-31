namespace Trailblazor.BrowserTests;

// Playwright's WebKit has no scrollbar-color, though Safari has it from 26.2, so the colors are checked in the others.
// Playwright's Firefox hides scrollbars by setting scrollbar-width: none, so widths are checked in Chromium, which hides
// them with a command-line switch instead.
public class ScrollbarTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The element's scrollbar-color, and --tb-border-strong as resolved at that element.
    private static Task<string[]> ColorsAsync(ILocator element) => element.EvaluateAsync<string[]>("""
        element => {
            const probe = element.appendChild(document.createElement('span'));
            probe.style.color = 'var(--tb-border-strong)';
            const border = getComputedStyle(probe).color;
            probe.remove();
            return [getComputedStyle(element).scrollbarColor, border];
        }
        """);

    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task Scrollbars_ShouldTakeThePalettesColorsInBothModes_WhenInATrailblazorScrollBox(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var scroll = page.Locator(".tb-data-grid__scroll").First;

        var light = await ColorsAsync(scroll);
        await page.EvaluateAsync("() => document.documentElement.dataset.tbTheme = 'dark'");
        var dark = await ColorsAsync(scroll);
        // A region with a palette of its own takes that palette's colors.
        await page.Locator(".tb-data-grid").First.EvaluateAsync("grid => grid.dataset.tbPalette = 'moss'");
        var moss = await ColorsAsync(scroll);

        Assert.Equal($"{light[1]} rgba(0, 0, 0, 0)", light[0]);
        Assert.Equal($"{dark[1]} rgba(0, 0, 0, 0)", dark[0]);
        Assert.Equal($"{moss[1]} rgba(0, 0, 0, 0)", moss[0]);
        Assert.NotEqual(light[1], dark[1]);
        Assert.NotEqual(dark[1], moss[1]);
    }

    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task Scrollbars_ShouldThemeThePageOnlyWithTheAttribute_WhenItIsOnTheRoot(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid");
        var root = page.Locator("html");

        var before = await ColorsAsync(root);
        await page.EvaluateAsync("() => document.documentElement.toggleAttribute('data-tb-scrollbars', true)");
        var after = await ColorsAsync(root);

        Assert.Equal("auto", before[0]);
        Assert.Equal($"{after[1]} rgba(0, 0, 0, 0)", after[0]);
        Assert.Equal(after[0], (await ColorsAsync(page.Locator("body")))[0]);
    }

    private async Task<IPage> OpenForcedAsync(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid", new() { ForcedColors = ForcedColors.Active });
        await page.EvaluateAsync("""
            () => {
                document.documentElement.toggleAttribute('data-tb-scrollbars', true);
                document.documentElement.style.setProperty('--tb-scrollbar-width', 'thin');
            }
            """);
        return page;
    }

    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task Scrollbars_ShouldKeepTheSystemColors_WhenColorsAreForced(string browser)
    {
        var page = await OpenForcedAsync(browser);

        await Expect(page.Locator("html")).ToHaveCSSAsync("scrollbar-color", "auto");
        await Expect(page.Locator(".tb-data-grid__scroll").First).ToHaveCSSAsync("scrollbar-color", "auto");
    }

    [Fact]
    public async Task Scrollbars_ShouldKeepTheSystemWidth_WhenColorsAreForced()
    {
        var page = await OpenForcedAsync("chromium");

        await Expect(page.Locator("html")).ToHaveCSSAsync("scrollbar-width", "auto");
        await Expect(page.Locator(".tb-data-grid__scroll").First).ToHaveCSSAsync("scrollbar-width", "auto");
    }

    [Fact]
    public async Task Scrollbars_ShouldStayHidden_WhenTrailblazorHidesThemForAnEdgeFade()
    {
        var page = await OpenAsync("chromium", "/dock-manager");
        await page.EvaluateAsync("() => document.documentElement.style.setProperty('--tb-scrollbar-width', 'thin')");

        await Expect(page.Locator(".tb-dock__tabs").First).ToHaveCSSAsync("scrollbar-width", "none");
    }

    // A test browser hides its scrollbars unless asked to draw them, and only a drawn bar has a width to measure.
    [Fact]
    public async Task ScrollLock_ShouldMeasureTheThinPageBar_WhenThePageOptsIn()
    {
        var page = await OpenAsync(BrowserFixture.ChromiumWithScrollbars, "/scroll-lock");
        await page.GetByRole(AriaRole.Button, new() { Name = "Grow", Exact = true }).ClickAsync();
        await page.WaitForFunctionAsync("() => innerWidth > document.documentElement.clientWidth");
        var wide = await page.EvaluateAsync<double>("() => innerWidth - document.documentElement.clientWidth");

        await page.EvaluateAsync("""
            () => {
                document.documentElement.toggleAttribute('data-tb-scrollbars', true);
                document.documentElement.style.setProperty('--tb-scrollbar-width', 'thin');
            }
            """);
        await page.WaitForFunctionAsync("wide => innerWidth - document.documentElement.clientWidth < wide", wide);

        await page.WaitForFunctionAsync("""
            () => parseFloat(document.documentElement.style.getPropertyValue('--_tb-page-scrollbar-right'))
                === innerWidth - document.documentElement.clientWidth
            """);
    }
}
