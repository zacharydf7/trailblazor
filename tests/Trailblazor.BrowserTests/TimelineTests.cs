using System.Globalization;

namespace Trailblazor.BrowserTests;

public class TimelineTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator History(IPage page) => page.GetByRole(AriaRole.List, new() { Name = "Trip history" });

    // For each event, whether its marker draws a line, and the gap from the line's end to the next event's dot.
    private const string LinesAndGaps = @"items => items.map(item => {
        const marker = item.querySelector('.tb-timeline__marker');
        const next = item.nextElementSibling?.querySelector('[data-part=dot]');
        const gap = next ? next.getBoundingClientRect().top - marker.getBoundingClientRect().bottom : 0;
        return [getComputedStyle(marker, '::after').content, String(gap)];
    })";

    // For each event, the side of its marker its body sits on, then its opposite content's side, if it has any.
    private const string Sides = @"items => items.map(item => {
        const middle = part => { const box = part.getBoundingClientRect(); return box.left + box.width / 2; };
        const marker = middle(item.querySelector('.tb-timeline__marker'));
        return ['.tb-timeline__body', '.tb-timeline__opposite'].map(selector => item.querySelector(selector))
            .filter(part => part).map(part => middle(part) < marker ? 'left' : 'right').join(' ');
    })";

    private static Task<string[]> SidesAsync(IPage page, string timeline) => page.GetByRole(AriaRole.List,
        new() { Name = timeline }).GetByRole(AriaRole.Listitem).EvaluateAllAsync<string[]>(Sides);

    private static BrowserNewContextOptions Window(int width) =>
        new() { ViewportSize = new() { Width = width, Height = 800 } };

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timeline_ShouldJoinEachDotToTheNextAndEndAtTheLast_WhenRendered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline");

        var items = await History(page).GetByRole(AriaRole.Listitem).EvaluateAllAsync<string[][]>(LinesAndGaps);

        Assert.Equal(["\"\"", "\"\"", "none"], items.Select(item => item[0]));
        Assert.All(items, item => Assert.InRange(double.Parse(item[1], CultureInfo.InvariantCulture), 0, 8));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timeline_ShouldKeepItsDotsAndLine_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline", new() { ForcedColors = ForcedColors.Active });
        var text = await SystemColorAsync(page, "CanvasText");
        var first = History(page).GetByRole(AriaRole.Listitem).First;

        await Expect(first.Locator("[data-part=dot]")).ToHaveCSSAsync("background-color", text);
        Assert.Equal(text, await first.Locator(".tb-timeline__marker")
            .EvaluateAsync<string>("marker => getComputedStyle(marker, '::after').backgroundColor"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowTimeline_ShouldLineUpItsDotsAndScrollSideways_WhenNarrowerThanItsEvents(string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline/row", Window(400));
        var status = page.GetByRole(AriaRole.List, new() { Name = "Order status" });

        var tops = await status.Locator("[data-part=dot]").EvaluateAllAsync<double[]>(
            "dots => dots.map(dot => { const box = dot.getBoundingClientRect(); return box.top + box.height / 2; })");
        var gaps = await status.GetByRole(AriaRole.Listitem).EvaluateAllAsync<double[]>(@"items => items.slice(0, -1)
            .map(item => item.nextElementSibling.querySelector('[data-part=dot]').getBoundingClientRect().left
                - item.querySelector('.tb-timeline__marker').getBoundingClientRect().right)");
        var lines = await status.Locator(".tb-timeline__marker").EvaluateAllAsync<string[]>(
            "markers => markers.map(marker => getComputedStyle(marker, '::after').height)");
        // The example puts its events at the start, which in a row is above the line.
        var above = await status.GetByRole(AriaRole.Listitem).EvaluateAllAsync<bool[]>(@"items => items.map(item =>
            item.querySelector('.tb-timeline__body').getBoundingClientRect().bottom
                <= item.querySelector('[data-part=dot]').getBoundingClientRect().top)");

        Assert.All(tops, top => Assert.Equal(tops[0], top, 0.5));
        Assert.All(gaps, gap => Assert.InRange(gap, 0, 8));
        Assert.Equal(["2px", "2px", "2px", "2px"], lines.Take(4));
        Assert.All(above, Assert.True);
        Assert.True(await status.EvaluateAsync<bool>("list => list.scrollWidth > list.clientWidth"));
        await status.FocusAsync();
        // WebKit on macOS scrolls for as long as an arrow key is held, so each is held until the list has moved.
        await page.Keyboard.DownAsync("ArrowRight");
        await Expect(status).Not.ToHaveJSPropertyAsync("scrollLeft", 0);
        await page.Keyboard.UpAsync("ArrowRight");
        // WebKit on Linux scrolls by the arrow keys smoothly, so the scroll has to end before the next key.
        await page.WaitForFunctionAsync("""
            () => {
                const left = document.querySelector('[aria-label="Order status"]').scrollLeft;
                const settled = left > 0 && left === window.lastLeft;
                window.lastLeft = left;
                return settled;
            }
            """);
        await page.Keyboard.DownAsync("ArrowLeft");
        // WebKit on macOS stretches the list past its start while the key is held, so scrollLeft goes below 0.
        await page.WaitForFunctionAsync("() => document.querySelector('[aria-label=\"Order status\"]').scrollLeft <= 0");
        await page.Keyboard.UpAsync("ArrowLeft");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowTimeline_ShouldEndEachEventJustOverItsDot_WhenItsEventsDifferInHeight(string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline/row", Window(1280));
        var status = page.GetByRole(AriaRole.List, new() { Name = "Order status" });

        // For each event, the gap from its last line of text above the line to the middle of the line.
        var gaps = await status.GetByRole(AriaRole.Listitem).EvaluateAllAsync<double[]>(@"items => items.map(item => {
            const line = item.querySelector('.tb-timeline__marker').getBoundingClientRect();
            const text = item.querySelector('.tb-timeline__body').lastElementChild.getBoundingClientRect();
            return line.top + line.height / 2 - text.bottom;
        })");

        Assert.True(gaps.Max() - gaps.Min() <= 1, $"The gaps to the line are {string.Join(", ", gaps)}.");
        Assert.InRange(gaps[0], 0, 32);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RowTimeline_ShouldKeepTheTextOnBothSidesNextToTheLine_WhenTheSidesDifferInHeight(string browser)
    {
        var page = await OpenAsync(browser, "/timeline-row-sides", Window(1280));

        foreach (var name in new[] { "End row", "Start row", "Alternate row" })
        {
            // For each event, the gaps from the line's middle to the text just above it and to the text just below it.
            var gaps = await page.GetByRole(AriaRole.List, new() { Name = name }).GetByRole(AriaRole.Listitem)
                .EvaluateAllAsync<double[][]>(@"items => items.map(item => {
                    const line = item.querySelector('.tb-timeline__marker').getBoundingClientRect();
                    const middle = line.top + line.height / 2;
                    const sides = [...item.querySelectorAll('.tb-timeline__body, .tb-timeline__opposite')];
                    const above = sides.find(side => side.getBoundingClientRect().bottom <= middle);
                    const below = sides.find(side => side.getBoundingClientRect().top >= middle);
                    return [middle - above.lastElementChild.getBoundingClientRect().bottom,
                        below.firstElementChild.getBoundingClientRect().top - middle];
                })");

            foreach (var side in new[] { 0, 1 })
            {
                var spread = gaps.Select(gap => gap[side]).ToArray();
                var message = $"{name}, side {side}: the gaps are {string.Join(", ", spread)}.";
                Assert.True(spread.Max() - spread.Min() <= 1, message);
                Assert.InRange(spread[0], 0, 32);
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timeline_ShouldPutItsEventsAndOppositeContentOnTheirSides_WhenTheWindowIsWide(string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline", Window(1000));

        Assert.Equal(["right left", "left right", "right", "left"], await SidesAsync(page, "Trail building"));
        Assert.Equal(["right left", "right left", "right left"], await SidesAsync(page, "Hike log"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StartTimeline_ShouldPutItsEventsBeforeTheLine_WhenGivenStart(string browser)
    {
        var page = await OpenAsync(browser, "/timeline-start", Window(1000));

        Assert.Equal(["left", "left"], await SidesAsync(page, "Booking steps"));
        Assert.Equal(["left right", "left right"], await SidesAsync(page, "Hike stops"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AlternateTimeline_ShouldFoldIntoOneColumn_WhenTheWindowIsNarrowerThanTheMediumBreakpoint(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline/sides", Window(600));

        Assert.Equal(["right right", "right right", "right", "right"], await SidesAsync(page, "Trail building"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timeline_ShouldMirrorItsSidesAndRow_WhenRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/examples/timeline", Window(1000));
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");

        var lefts = await page.GetByRole(AriaRole.List, new() { Name = "Order status" }).Locator("[data-part=dot]")
            .EvaluateAllAsync<double[]>("dots => dots.map(dot => dot.getBoundingClientRect().left)");

        Assert.Equal(["left right", "right left", "left", "right"], await SidesAsync(page, "Trail building"));
        Assert.Equal(["left right", "left right", "left right"], await SidesAsync(page, "Hike log"));
        Assert.Equal(lefts.OrderDescending(), lefts);
    }
}
