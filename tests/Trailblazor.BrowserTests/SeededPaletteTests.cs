namespace Trailblazor.BrowserTests;

public class SeededPaletteTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    public static TheoryData<string, string> BrowsersAndModes => new(
        from browser in AllBrowsers.Names from mode in new[] { "light", "dark" } select (browser, mode));

    [Theory, MemberData(nameof(BrowsersAndModes))]
    public async Task Palette_ShouldDrawComponentsInTheSeededColors_WhenInEachMode(string browser, string mode)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/seeded-palette");
        await page.EvaluateAsync("() => document.documentElement.dataset.tbPalette = 'brand'");
        await SetThemeAsync(page, mode);
        var brand = page.GetByTestId("brand");
        var save = brand.GetByRole(AriaRole.Button, new() { Name = "Save" });

        await Expect(save).ToHaveCSSAsync("background-color", await SwatchAsync(page, "--tb-color-primary", mode));
        await Expect(save).ToHaveCSSAsync("color", await SwatchAsync(page, "--tb-color-on-primary", mode));
        var body = page.Locator("body");
        await Expect(body).ToHaveCSSAsync("background-color", await SwatchAsync(page, "--tb-color-background", mode));
        await Expect(body).ToHaveCSSAsync("color", await SwatchAsync(page, "--tb-color-text", mode));
        var surface = page.GetByTestId("surface");
        await Expect(surface).ToHaveCSSAsync("background-color", await SwatchAsync(page, "--tb-color-surface", mode));
        await Expect(surface).ToHaveCSSAsync("color", await SwatchAsync(page, "--tb-color-text", mode));
        await Expect(brand.GetByRole(AriaRole.Button, new() { Name = "Cancel" }))
            .ToHaveCSSAsync("color", await SwatchAsync(page, "--tb-color-neutral-text", mode));
        // The chart's first two series take the chart seeds.
        await Expect(brand.Locator("g[data-series='Lake'] > rect").First)
            .ToHaveCSSAsync("fill", await SwatchAsync(page, "--tb-chart-series-1", mode));
        await Expect(brand.Locator("g[data-series='Ridge'] > rect").First)
            .ToHaveCSSAsync("fill", await SwatchAsync(page, "--tb-chart-series-2", mode));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Region_ShouldTakeAListedPalettesColors_WhenItChoosesThePaletteByName(string browser)
    {
        var page = await OpenAsync(browser, "/palette-region");
        await SetThemeAsync(page, "light");
        var region = page.GetByTestId("tenant").GetByRole(AriaRole.Button, new() { Name = "Save" });

        await Expect(region).ToHaveCSSAsync("background-color", await SwatchAsync(page, "--tb-color-primary", "light"));
        Assert.NotEqual(await BackgroundAsync(page.GetByTestId("page").GetByRole(AriaRole.Button)),
            await BackgroundAsync(region));
    }

    public static TheoryData<string, string> BrowsersAndRenderers => new(
        from browser in AllBrowsers.Names from renderer in new[] { "Server", "WebAssembly" } select (browser, renderer));

    [Theory, MemberData(nameof(BrowsersAndRenderers))]
    public async Task PaletteStyle_ShouldColorARegionThatNamesItsPalette_WhenItRendersInteractively(string browser,
        string renderer)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, $"/palette-style?mode={renderer.ToLowerInvariant()}");
        await Expect(page.GetByTestId("renderer")).ToHaveTextAsync(renderer);
        await SetThemeAsync(page, "dark");
        var region = page.GetByTestId("acme").GetByRole(AriaRole.Button, new() { Name = "Save" });

        await Expect(region).ToHaveCSSAsync("background-color", await SwatchAsync(page, "--tb-color-primary", "dark"));
        Assert.NotEqual(await BackgroundAsync(page.GetByTestId("page").GetByRole(AriaRole.Button)),
            await BackgroundAsync(region));
    }

    private static Task<string> BackgroundAsync(ILocator element) =>
        element.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");

    // The seeded token's color as this browser computes it.
    private static Task<string> SwatchAsync(IPage page, string token, string mode) =>
        page.GetByTestId($"{token}-{mode}").EvaluateAsync<string>("swatch => getComputedStyle(swatch).color");
}
