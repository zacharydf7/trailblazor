namespace Trailblazor.BrowserTests;

public class HideTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hide_ShouldShowEachButtonOnlyInItsRange_WhenTheWindowCrossesTheBreakpoints(string browser)
    {
        var page = await OpenAsync(browser, "/hide");
        var widths = new[] { 639, 640, 767, 768, 1023, 1024 };

        foreach (var width in widths)
        {
            await page.SetViewportSizeAsync(width, 600);
            await ExpectShown(Button(page, "From md"), width >= 768);
            await ExpectShown(Button(page, "Below md"), width < 768);
            await ExpectShown(Button(page, "Sm to lg"), width is >= 640 and < 1024);
            await Expect(Button(page, "Always")).ToBeVisibleAsync();
        }
    }

    // A wrapper with a box would hold both buttons as one item of the row, with no gap between them.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hide_ShouldLeaveItsContentTheItemsOfTheRowAroundIt_WhenShown(string browser)
    {
        var page = await OpenAsync(browser, "/hide");

        var always = await Button(page, "Always").BoundingBoxAsync();
        var first = await Button(page, "From md").BoundingBoxAsync();
        var second = await Button(page, "Also from md").BoundingBoxAsync();

        var gap = first!.X - (always!.X + always.Width);
        Assert.True(gap > 8, $"The gap was {gap}px.");
        Assert.Equal(gap, second!.X - (first.X + first.Width), tolerance: 0.5);
        Assert.Equal(always.Y, second.Y, tolerance: 0.5);
    }

    // Blazor's script never loads, so the page stays as the server prerendered it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Hide_ShouldShowTheRightContent_WhenThePageIsNotInteractiveYet(string browser)
    {
        var page = await OpenStaticAsync(browser, "/hide", new() { ViewportSize = new() { Width = 700, Height = 800 } });
        await page.RouteAsync("**/_framework/blazor.web*.js", route => route.AbortAsync());

        await page.ReloadAsync();

        await Expect(page.Locator("main[data-interactive]")).ToHaveCountAsync(0);
        await Expect(Button(page, "Below md")).ToBeVisibleAsync();
        await Expect(Button(page, "From md")).ToBeHiddenAsync();
        await Expect(Button(page, "Sm to lg")).ToBeVisibleAsync();
        // Only the browser knows the width, so the media query renders what InitialMatches assumes, or nothing.
        await Expect(page.GetByText("Moving map")).ToBeVisibleAsync();
        await Expect(page.GetByText("Narrow content")).ToHaveCountAsync(0);
        await Expect(page.GetByText("Wide content")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MediaQuery_ShouldRenderOnlyWhatMatches_WhenTheWindowIsResized(string browser)
    {
        var page = await OpenAsync(browser, "/hide");
        var narrow = page.GetByTestId("narrow");
        await Expect(page.GetByText("Wide content")).ToBeVisibleAsync();
        await Expect(narrow).ToHaveTextAsync("False");

        await page.SetViewportSizeAsync(767, 600);
        await Expect(page.GetByText("Narrow content")).ToBeVisibleAsync();
        await Expect(page.GetByText("Wide content")).ToHaveCountAsync(0);
        await Expect(narrow).ToHaveTextAsync("True");
        await page.SetViewportSizeAsync(768, 600);

        await Expect(page.GetByText("Wide content")).ToBeVisibleAsync();
        await Expect(page.GetByText("Narrow content")).ToHaveCountAsync(0);
        await Expect(narrow).ToHaveTextAsync("False");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MediaQuery_ShouldFollowAMediaFeature_WhenTheBrowserChangesIt(string browser)
    {
        var page = await OpenAsync(browser, "/hide");
        await Expect(page.GetByText("Moving map")).ToBeVisibleAsync();

        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(page.GetByText("Still map")).ToBeVisibleAsync();
        await Expect(page.GetByText("Moving map")).ToHaveCountAsync(0);
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });

        await Expect(page.GetByText("Moving map")).ToBeVisibleAsync();
        await Expect(page.GetByText("Still map")).ToHaveCountAsync(0);
    }

    // Each page opens on a device set to the other mode, so the test fails if a class follows the device instead.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HideByMode_ShouldShowEachPictureOnlyInItsMode_WhenThePageOrARegionSetsTheTheme(string browser)
    {
        const string Dark = "Dark region in dark";
        const string Inner = "Inner region in light";

        var light = await OpenStaticAsync(browser, "/hide-by-mode", new() { ColorScheme = ColorScheme.Dark });
        await SetThemeAsync(light, "light");
        var dark = await OpenStaticAsync(browser, "/hide-by-mode", new() { ColorScheme = ColorScheme.Light });
        await SetThemeAsync(dark, "dark");

        Assert.Equal(["Page in light", Dark, Inner, "Device in dark"], await ShownAsync(light));
        Assert.Equal(["Page in dark", Dark, Inner, "Device in light"], await ShownAsync(dark));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HideByMode_ShouldFollowTheDevice_WhenTheThemeIsSystem(string browser)
    {
        var page = await OpenStaticAsync(browser, "/hide-by-mode", new() { ColorScheme = ColorScheme.Dark });
        await SetThemeAsync(page, "system");
        Assert.Contains("Page in dark", await ShownAsync(page));
        Assert.DoesNotContain("Page in light", await ShownAsync(page));

        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        Assert.Contains("Page in light", await ShownAsync(page));
        Assert.DoesNotContain("Page in dark", await ShownAsync(page));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HideByMode_ShouldLeaveTheElementsOwnDisplay_WhenItShows(string browser)
    {
        var page = await OpenStaticAsync(browser, "/hide-by-mode");
        await SetThemeAsync(page, "light");

        Assert.Equal(["inline-flex", "flex", "none"], await DisplaysAsync());
        await page.SetViewportSizeAsync(700, 600);
        await Expect(page.GetByTestId("from-md")).ToBeVisibleAsync();
        Assert.Equal(["inline-flex", "flex", "block"], await DisplaysAsync());
        await SetThemeAsync(page, "dark");
        Assert.Equal(["none", "none", "none"], await DisplaysAsync());

        Task<string[]> DisplaysAsync() => page.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('[data-testid]')].map(element => getComputedStyle(element).display)");
    }

    private static Task<string[]> ShownAsync(IPage page) => page.EvaluateAsync<string[]>(
        "() => [...document.querySelectorAll('main p')].filter(line => line.checkVisibility()).map(line => line.textContent)");

    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static Task ExpectShown(ILocator locator, bool shown) =>
        shown ? Expect(locator).ToBeVisibleAsync() : Expect(locator).ToBeHiddenAsync();
}
