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

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ThemeService_ShouldColorButtonsAndTheirHover_WhenASeededPaletteIsSetAtRuntime(string browser)
    {
        var page = await OpenAsync(browser, "/runtime-palette", new() { ReducedMotion = ReducedMotion.Reduce });
        await SetThemeAsync(page, "light");
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });
        await save.HoverAsync();
        var defaultHover = await BackgroundAsync(save);
        var primary = await SwatchAsync(page, "--tb-color-primary", "light");

        await page.GetByRole(AriaRole.Button, new() { Name = "Use acme" }).ClickAsync();

        await Expect(save).ToHaveCSSAsync("background-color", primary);
        await save.HoverAsync();
        var hover = await BackgroundAsync(save);
        Assert.NotEqual(defaultHover, hover);
        Assert.NotEqual(primary, hover);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ThemeHead_ShouldBringBackARuntimeSeededPalette_WhenThePageReloadsAndNavigates(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenAsync(browser, "/runtime-palette",
            new() { ColorScheme = ColorScheme.Light, ReducedMotion = ReducedMotion.Reduce });
        var primary = await SwatchAsync(page, "--tb-color-primary", "light");
        await page.GetByRole(AriaRole.Button, new() { Name = "Use acme" }).ClickAsync();
        await Expect(page.Locator("html")).ToHaveAttributeAsync("data-tb-palette", "acme");

        // A static page runs no app code, so only the head script can bring the palette's CSS back.
        await page.GotoAsync(new Uri(new Uri(page.Url), "/static-palette").ToString());
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });
        await Expect(save).ToHaveCSSAsync("background-color", primary);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.EvaluateAsync("() => window.stayedOnThePage = true");
        await page.GetByRole(AriaRole.Link, new() { Name = "Again" }).ClickAsync();
        await Expect(page.GetByText("Second visit")).ToBeVisibleAsync();

        Assert.True(await page.EvaluateAsync<bool>("() => window.stayedOnThePage === true"));
        await Expect(save).ToHaveCSSAsync("background-color", primary);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ThemeHead_ShouldKeepTheServersColorsForAListedPalette_WhenRememberedCssIsOlder(string browser)
    {
        Assert.SkipWhen(Popped, LeavesThePage);
        var page = await OpenStaticAsync(browser, "/static-palette",
            new() { ColorScheme = ColorScheme.Light, ReducedMotion = ReducedMotion.Reduce });
        // CSS remembered before the app changed the listed palette's seeds.
        await page.EvaluateAsync("""
            () => {
                localStorage.setItem('trailblazor.tbPalette', 'tenant');
                localStorage.setItem('trailblazor.tbPaletteStyle',
                    '@layer tb.themes { [data-tb-palette="tenant"] { --tb-color-primary: rgb(255, 0, 0); } }');
            }
            """);
        await page.ReloadAsync();
        var save = page.GetByRole(AriaRole.Button, new() { Name = "Save" });
        var primary = await page.GetByTestId("tenant-primary")
            .EvaluateAsync<string>("swatch => getComputedStyle(swatch).color");
        await Expect(save).ToHaveCSSAsync("background-color", primary);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.EvaluateAsync(
            "() => { window.navigated = new Promise(done => Blazor.addEventListener('enhancedload', done)); }");

        await page.GetByRole(AriaRole.Link, new() { Name = "Again" }).ClickAsync();

        await page.EvaluateAsync("() => window.navigated");
        await Expect(page.GetByText("Second visit")).ToBeVisibleAsync();
        await Expect(save).ToHaveCSSAsync("background-color", primary);
    }

    private static Task<string> BackgroundAsync(ILocator element) =>
        element.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor");

    // The seeded token's color as this browser computes it.
    private static Task<string> SwatchAsync(IPage page, string token, string mode) =>
        page.GetByTestId($"{token}-{mode}").EvaluateAsync<string>("swatch => getComputedStyle(swatch).color");
}
