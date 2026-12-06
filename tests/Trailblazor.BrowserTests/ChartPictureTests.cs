namespace Trailblazor.BrowserTests;

public class ChartPictureTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The chart's surface and its first bar's fill as the page shows them, each turned into a hex color by a pixel.
    private const string ShownColors = """
        chart => {
            const hex = css => {
                const context = document.createElement('canvas').getContext('2d');
                context.fillStyle = css;
                context.fillRect(0, 0, 1, 1);
                const [red, green, blue] = context.getImageData(0, 0, 1, 1).data;
                return '#' + [red, green, blue].map(part => part.toString(16).padStart(2, '0')).join('');
            };
            const probe = chart.appendChild(document.createElement('span'));
            probe.style.color = 'var(--tb-color-surface)';
            const surface = getComputedStyle(probe).color;
            probe.remove();
            return [hex(surface), hex(getComputedStyle(chart.querySelector("g[data-series='Rescues'] rect")).fill)];
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToPngAsync_ShouldBringAPngOfTheAskedSizeToDotNet_WhenCalled(string browser)
    {
        var page = await OpenAsync(browser, "/chart-picture");

        await page.GetByRole(AriaRole.Button, new() { Name = "Make pictures" }).ClickAsync();

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Pictures" }))
            .ToHaveTextAsync("chart 640x360, pie 300x200, sparkline 120x32, colors resolved");
    }

    // The colors are resolved where the chart is, so one in a dark region with its own palette is drawn in those.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToSvgAsync_ShouldDrawInTheColorsTheChartShows_WhenThePageOrItsRegionIsDark(string browser)
    {
        var page = await OpenAsync(browser, "/chart-picture");
        var (pageChart, regionChart) = (page.GetByTestId("page-chart"), page.GetByTestId("region-chart"));

        var light = await MakeSvgAsync(page, "");
        var region = await page.GetByTestId("region-svg").TextContentAsync() ?? "";
        var (lightColors, regionColors) = (await ShownColorsAsync(pageChart), await ShownColorsAsync(regionChart));
        await SetThemeAsync(page, "dark");
        var dark = await MakeSvgAsync(page, light);
        var darkColors = await ShownColorsAsync(pageChart);

        AssertDrawnIn(light, lightColors);
        AssertDrawnIn(dark, darkColors);
        AssertDrawnIn(region, regionColors);
        Assert.NotEqual(lightColors[0], darkColors[0]);
        Assert.NotEqual(darkColors[0], regionColors[0]);
    }

    private static async Task<string> MakeSvgAsync(IPage page, string previous)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Make SVGs" }).ClickAsync();
        var svg = page.GetByTestId("page-svg");
        await Expect(svg).Not.ToHaveTextAsync(previous);
        return await svg.TextContentAsync() ?? "";
    }

    private static Task<string[]> ShownColorsAsync(ILocator chart) => chart.EvaluateAsync<string[]>(ShownColors);

    private static void AssertDrawnIn(string svg, string[] colors)
    {
        Assert.Contains($"<rect width=\"640\" height=\"360\" fill=\"{colors[0]}\"/>", svg);
        Assert.Contains($"fill=\"{colors[1]}\"", svg);
    }
}
