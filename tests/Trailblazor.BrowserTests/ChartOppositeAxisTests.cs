using System.Globalization;

namespace Trailblazor.BrowserTests;

// A second value axis, on the side opposite the first, in both writing directions and on a horizontal chart.
public class ChartOppositeAxisTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Chart(IPage page, string title) => page.GetByRole(AriaRole.Figure, new() { Name = title });

    private static float Middle(LocatorBoundingBoxResult box, bool across) =>
        across ? box.X + box.Width / 2 : box.Y + box.Height / 2;

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) =>
        await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("The element isn't shown.");

    // The pages keep the machine's culture, which may write "43 %".
    private static string Share(double share) => share.ToString("P0", CultureInfo.CurrentCulture);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Axes_ShouldSitEitherSideOfThePlotAndMarkTheSameHeights_WhenTheyShowOneMeasureInTwoUnits(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/two-units");
        var chart = Chart(page, "Afternoon highs at the summit");
        foreach (var direction in new[] { "ltr", "rtl" })
        {
            await page.EvaluateAsync($"() => {{ document.documentElement.dir = '{direction}'; }}");
            var plot = await BoxAsync(chart.Locator("[data-part=plot]"));
            var celsius = chart.Locator(".tb-chart__y:not(.tb-chart__y--opposite) > span:not(.tb-chart__y-sizer)");
            var fahrenheit = chart.Locator(".tb-chart__y--opposite > span:not(.tb-chart__y-sizer)");
            var first = await BoxAsync(celsius.Filter(new() { HasTextString = "10" }));
            var second = await BoxAsync(fahrenheit.Filter(new() { HasTextString = "50" }));

            // The first axis is at the plot's start and the second at its end, which swap right to left.
            var (start, end) = direction == "ltr" ? (first, second) : (second, first);
            Assert.True(start.X + start.Width <= plot.X + 1, $"{direction}: a label ends at {start.X + start.Width}.");
            Assert.True(end.X >= plot.X + plot.Width - 1, $"{direction}: a label starts at {end.X}.");
            // 50 °F is 10 °C, a third of the way up the plot.
            Assert.InRange(Middle(first, false) - (plot.Y + plot.Height * 2 / 3), -1.5, 1.5);
            Assert.InRange(Middle(second, false) - Middle(first, false), -1.5, 1.5);
            // The second axis's title is level with the first's, toward its own side.
            var titles = (await BoxAsync(chart.Locator("[data-part=y-title]")),
                await BoxAsync(chart.Locator("[data-part=opposite-y-title]")));
            Assert.InRange(titles.Item2.Y - titles.Item1.Y, -1, 1);
            Assert.Equal(direction == "ltr", titles.Item2.X > titles.Item1.X);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Points_ShouldBeNamedWithTheirAxis_WhenTheKeysMoveBetweenTheSeriesOfTwoAxes(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/two-axes");
        var plot = Chart(page, "Trail reports by cause").Locator("[data-part=plot]");
        var focused = page.Locator(":focus");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");

        await plot.Locator("[tabindex='0']").FocusAsync();
        await Expect(focused).ToHaveAccessibleNameAsync("Fallen trees, Reports (Number of reports): 46, 1 of 5");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(focused).ToHaveAccessibleNameAsync(
            $"Fallen trees, Running share (Share of all reports): {Share(0.43)}, 1 of 5");
        // The tooltip keeps the series' name alone.
        await Expect(Chart(page, "Trail reports by cause").Locator(".tb-chart__tooltip-name"))
            .ToHaveTextAsync(["Reports", "Running share"]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HorizontalChart_ShouldHaveItsSecondAxisOverThePlot_WhenThePageRunsEitherWay(string browser)
    {
        var page = await OpenAsync(browser, "/chart-opposite-axis");
        var chart = Chart(page, "Hikers and their share");
        foreach (var direction in new[] { "ltr", "rtl" })
        {
            await page.EvaluateAsync($"() => {{ document.documentElement.dir = '{direction}'; }}");
            var plot = await BoxAsync(chart.Locator("[data-part=plot]"));
            var hikers = await BoxAsync(chart.Locator("g[data-series='Hikers'] rect").Nth(0));
            var share = await BoxAsync(chart.Locator("g[data-series='Share'] rect").Nth(1));
            var forty = await BoxAsync(chart.Locator(".tb-chart__x-row:not(.tb-chart__x-row--opposite) span")
                .Filter(new() { HasTextString = "40" }));
            var sixty = await BoxAsync(chart.Locator(".tb-chart__x-row--opposite span")
                .Filter(new() { HasTextString = Share(0.6) }));

            // The first axis is under the plot and the second over it.
            Assert.True(forty.Y >= plot.Y + plot.Height - 1, $"{direction}: 40 is at {forty.Y}.");
            Assert.True(sixty.Y + sixty.Height <= plot.Y + 1, $"{direction}: 60% ends at {sixty.Y + sixty.Height}.");
            // Each bar ends at its own axis's value, which is at the left end right to left.
            float End(LocatorBoundingBoxResult bar) => direction == "ltr" ? bar.X + bar.Width : bar.X;
            Assert.InRange(Middle(forty, true) - End(hikers), -1.5, 1.5);
            Assert.InRange(Middle(sixty, true) - End(share), -1.5, 1.5);
            await Expect(chart.Locator("[data-part=opposite-y-title]")).ToHaveTextAsync("Share of hikers");
        }
    }
}
