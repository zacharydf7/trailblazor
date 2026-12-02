using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class StatisticTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Statistic_ShouldKeepEachLinesHeight_WhenItsDataLoads(string browser)
    {
        var page = await OpenAsync(browser, "/examples/statistic/loading");
        var hikers = page.Tb().Statistic("Hikers this week");
        Assert.True(await hikers.IsBusyAsync());

        async Task<double[]> HeightsAsync() => await hikers.Element.EvaluateAsync<double[]>(
            "statistic => [statistic, ...statistic.children].map(part => part.getBoundingClientRect().height)");

        var loading = await HeightsAsync();
        await page.Tb().Switch("Loading").UncheckAsync();
        await Expect(hikers.Element).Not.ToHaveAttributeAsync("aria-busy", "true");
        var loaded = await HeightsAsync();

        // The statistic, its label, value, change and trend, each as tall loading as loaded.
        Assert.Equal(5, loaded.Length);
        Assert.All(loading.Zip(loaded), pair => Assert.Equal(pair.Second, pair.First, tolerance: 0.5));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Change_ShouldKeepItsArrowInTheTextColor_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/statistic/change", new() { ForcedColors = ForcedColors.Active });
        var text = await SystemColorAsync(page, "CanvasText");
        var change = page.Tb().Statistic("Rescue calls").Element.Locator(".tb-statistic__change");

        // The tone's color is gone, and the arrow still says which way the figure went.
        await Expect(change).ToHaveCSSAsync("color", text);
        await Expect(change.Locator("svg")).ToBeVisibleAsync();
        await Expect(change.Locator("svg")).ToHaveCSSAsync("fill", text);
    }
}
