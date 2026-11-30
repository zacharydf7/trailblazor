namespace Trailblazor.BrowserTests;

// A series past the theme's eight colors differs from the one with its color by more than the color.
public class ChartColorTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Looks = """
        marks => marks.map(mark => {
            const style = getComputedStyle(mark);
            return `${style.fill} ${style.stroke} ${style.strokeDasharray}`;
        })
        """;

    private static ILocator Chart(IPage page, string title) => page.GetByRole(AriaRole.Figure, new() { Name = title });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RepeatedSeries_ShouldBeDashedOrOutlined_WhenPastTheEighth(string browser)
    {
        var page = await OpenAsync(browser, "/chart-repeat");
        var first = await SystemColorAsync(page, "var(--tb-chart-series-1)");

        // The ninth line has the first's color, and dashes.
        var lines = Chart(page, "Lines").Locator("[data-part=plot] path.tb-chart__line");
        await Expect(lines).ToHaveCountAsync(10);
        await Expect(lines.Nth(8)).ToHaveCSSAsync("stroke", first);
        await Expect(lines.Nth(0)).ToHaveCSSAsync("stroke-dasharray", "none");
        await Expect(lines.Nth(8)).Not.ToHaveCSSAsync("stroke-dasharray", "none");
        Assert.Equal(await lines.EvaluateAllAsync<string[]>(Looks),
            await Chart(page, "Lines").Locator("[data-part=legend] line").EvaluateAllAsync<string[]>(Looks));

        // The ninth bar is a tint inside an outline of the first's color, and so is its legend key.
        var bars = Chart(page, "Bars").Locator("g[data-series] > rect:first-child");
        await Expect(bars.Nth(0)).ToHaveCSSAsync("fill", first);
        await Expect(bars.Nth(8)).ToHaveCSSAsync("stroke", first);
        await Expect(bars.Nth(8)).Not.ToHaveCSSAsync("fill", first);
        var keys = Chart(page, "Bars").Locator("[data-part=legend] rect");
        Assert.Equal(await bars.EvaluateAllAsync<string[]>(Looks), await keys.EvaluateAllAsync<string[]>(Looks));

        // The ninth slice and its key too.
        var slices = Chart(page, "Slices").Locator("path.tb-pie__slice");
        await Expect(slices.Nth(8)).ToHaveCSSAsync("stroke", first);
        await Expect(slices.Nth(8)).Not.ToHaveCSSAsync("fill", first);
        await Expect(Chart(page, "Slices").Locator("[data-part=legend] rect").Nth(8)).ToHaveCSSAsync("stroke", first);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RepeatedSeries_ShouldTakeTheForcedColorsPatterns_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/chart-repeat", new() { ForcedColors = ForcedColors.Active });
        var text = await SystemColorAsync(page, "CanvasText");

        // The ninth series is drawn as the first is, as a fifth already is in forced colors.
        var lines = Chart(page, "Lines").Locator("[data-part=plot] path.tb-chart__line");
        await Expect(lines.Nth(8)).ToHaveCSSAsync("stroke-dasharray", "none");
        await Expect(Chart(page, "Bars").Locator("g[data-series] > rect:first-child").Nth(8))
            .ToHaveCSSAsync("fill", text);
    }
}
