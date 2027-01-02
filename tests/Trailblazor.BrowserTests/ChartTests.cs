using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class ChartTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    // Where the labels, grid lines and the first series' markers are on the screen. A label with no width is one the
    // axis has thinned out.
    private const string Positions = """
        chart => {
            const middle = element => {
                const box = element.getBoundingClientRect();
                return [box.left + box.width / 2, box.top + box.height / 2];
            };
            const all = selector => [...chart.querySelectorAll(selector)].map(middle);
            return {
                valueLabels: all('.tb-chart__y > span:not(.tb-chart__y-sizer)').map(at => at[1]),
                gridLines: all('.tb-chart__grid').map(at => at[1]),
                placeLabels: [...chart.querySelectorAll('.tb-chart__x > span')].map(label => {
                    const box = label.getBoundingClientRect();
                    return box.width > 0 ? [box.left, box.right] : null;
                }),
                markers: all('.tb-chart__series--1 > .tb-chart__marker').map(at => at[0]),
            };
        }
        """;

    private const string Dashes = "lines => lines.map(line => getComputedStyle(line).strokeDasharray)";

    // How the first bar under each element is filled and outlined.
    private const string FillsAndDashes = """
        groups => groups.map(group => {
            const style = getComputedStyle(group.querySelector('rect'));
            return `${style.fill} ${style.strokeDasharray}`;
        })
        """;

    private static ILocator Chart(IPage page, string title) => page.GetByRole(AriaRole.Figure, new() { Name = title });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Labels_ShouldSitOnTheirGridLinesAndMarks_WhenTheChartIsAnyWidthAndDirection(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/lines");

        foreach (var (direction, width) in new[] { ("ltr", 1280), ("rtl", 1280), ("ltr", 400), ("rtl", 400) })
        {
            await page.SetViewportSizeAsync(width, 800);
            await page.EvaluateAsync("direction => { document.documentElement.dir = direction; }", direction);

            var at = await Chart(page, "Trail temperature").EvaluateAsync<ChartPositions>(Positions);

            Assert.Equal(at.GridLines.Length, at.ValueLabels.Length);
            Assert.All(at.GridLines.Zip(at.ValueLabels), pair => Assert.InRange(pair.Second - pair.First, -1, 1));
            Assert.Equal(10, at.Markers.Length);
            var shown = at.PlaceLabels.Select((label, place) => (label, place)).Where(one => one.label is not null)
                .ToList();
            Assert.True(shown.Count >= 2, $"{shown.Count} place labels show at {width} pixels, {direction}.");
            Assert.All(shown, one =>
                Assert.InRange((one.label![0] + one.label[1]) / 2 - at.Markers[one.place], -1, 1));
            Assert.Equal(direction == "rtl", at.Markers[0] > at.Markers[^1]);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PlaceLabels_ShouldNotOverlap_WhenTheChartIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/long");
        var chart = Chart(page, "Hikers a day this season");

        await page.SetViewportSizeAsync(1280, 800);
        var wide = await ShownPlaceLabelsAsync(chart);
        await page.SetViewportSizeAsync(400, 800);
        var narrow = await ShownPlaceLabelsAsync(chart);

        foreach (var labels in new[] { wide, narrow })
        {
            Assert.True(labels.Count >= 2, $"{labels.Count} place labels show.");
            Assert.All(labels.Zip(labels.Skip(1)), pair => Assert.True(pair.Second[0] >= pair.First[1],
                $"A label starts at {pair.Second[0]}, before the one before it ends at {pair.First[1]}."));
        }

        Assert.True(wide.Count > narrow.Count, $"{wide.Count} labels show wide and {narrow.Count} narrow.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PlaceLabels_ShouldShowAName_WhenItsOwnHalfFitsBesideItsMarkThoughTheLongestNamesWouldNot(
        string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/long-names");
        var chart = Chart(page, "Rescues by trail this year");

        // The first of six places is half a place from the axis's start. Its name has 26 characters and the longest
        // 32, so an axis 12 times 14.5 characters wide leaves room for half the first name there, not half the longest.
        var first = await chart.EvaluateAsync<double>("""
            chart => {
                const axis = chart.querySelector('.tb-chart__x');
                const probe = axis.appendChild(document.createElement('span'));
                probe.textContent = '0';
                const ch = probe.getBoundingClientRect().width;
                probe.remove();
                chart.style.inlineSize = '60rem';
                chart.style.inlineSize = `calc(60rem + ${12 * 14.5 * ch - axis.getBoundingClientRect().width}px)`;
                return axis.children[0].getBoundingClientRect().width;
            }
            """);

        Assert.True(first > 0, "Eagle Ridge to Pine Hollow is left out.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PlaceLabels_ShouldStayInsideTheAxis_WhenANameIsWiderThanTheRoomBesideItsMark(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/long-names");
        var chart = Chart(page, "Rescues by trail this year");

        foreach (var (direction, width) in new[] { ("ltr", 1280), ("rtl", 1280), ("ltr", 390), ("rtl", 390) })
        {
            await page.SetViewportSizeAsync(width, 800);
            await page.EvaluateAsync("direction => { document.documentElement.dir = direction; }", direction);

            // The axis's start and end, then each shown label's start and end.
            var edges = await chart.Locator(".tb-chart__x").EvaluateAsync<double[][]>("""
                axis => [axis, ...axis.children].map(part => part.getBoundingClientRect())
                    .filter(box => box.width > 0).map(box => [box.left, box.right])
                """);

            var (start, end) = (edges[0][0], edges[0][1]);
            Assert.All(edges.Skip(1), label => Assert.True(label[0] >= start - 0.5 && label[1] <= end + 0.5,
                $"A label runs from {label[0]} to {label[1]}, outside {start} to {end}, at {width}px, {direction}."));
            if (width > 1000)
            {
                Assert.True(edges.Length > 2, $"{edges.Length - 1} place labels show at {width} pixels, {direction}.");
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scale_ShouldPlaceItemsByTheirDatesAndFollowTheNearest_WhenContinuous(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/scale");
        var chart = Chart(page, "Snow depth at the pass");
        var plot = chart.Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        // The readings run from January 3 to February 19, 47 days, and the fourth, of January 15, is 12 days in.
        var fourth = await plot.Locator("circle.tb-chart__marker").Nth(3).BoundingBoxAsync();
        Assert.InRange(fourth!.X + fourth.Width / 2 - (box!.X + box.Width * 12 / 47), -1, 1);

        // A fifth of the way along is January 12, nearer the reading of the 15th than the one of the 7th. On an even
        // scale it would be the second of the eight readings.
        await page.Mouse.MoveAsync(box.X + box.Width * 0.2f, box.Y + 10);
        await Expect(chart.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Jan 15");
        var line = await plot.Locator(".tb-chart__crosshair").BoundingBoxAsync();
        Assert.InRange(line!.X - (box.X + box.Width * 12 / 47), -1.5, 1.5);

        // The keys still go item by item.
        await plot.Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Jan 6, Depth: 55, 2 of 8");

        // The axis marks every seventh day, and shows only the marks that fit. A mark is written as the machine's
        // culture writes a month and a day, "Jan 3" in one and "Jan 03" in another, since the test's pages keep
        // that culture. The first mark is on the plot's edge, and its label starts there.
        var written = CultureInfo.CurrentCulture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM");
        await Expect(chart.Locator(".tb-chart__x > span")).ToHaveTextAsync(Enumerable.Range(0, 7).Select(week =>
            new DateOnly(2026, 1, 3).AddDays(7 * week).ToString(written, CultureInfo.CurrentCulture)).ToArray());
        var first = await chart.Locator(".tb-chart__x > span").First.BoundingBoxAsync();
        Assert.InRange(first!.X - box.X, -1, 1);

        // Right to left, the first reading is at the right edge, its label ends there, and the pointer still finds
        // the nearest reading.
        await page.SetViewportSizeAsync(1280, 800);
        await page.EvaluateAsync("() => { document.documentElement.dir = 'rtl'; }");
        box = await plot.BoundingBoxAsync();
        first = await chart.Locator(".tb-chart__x > span").First.BoundingBoxAsync();
        Assert.InRange(first!.X + first.Width - (box!.X + box.Width), -1, 1);
        await page.Mouse.MoveAsync(box.X + box.Width * 0.8f, box.Y + 10);
        await Expect(chart.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Jan 15");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScaleLabels_ShouldNotOverlap_WhenMarksAreOnThePlotsEdges(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/scale-numbers");
        var chart = Chart(page, "Elevation along the ridge trail");
        await Expect(chart.Locator(".tb-chart__x > span")).ToHaveTextAsync(
            ["0 km", "1 km", "2 km", "3 km", "4 km", "5 km", "6 km"]);

        // The labels at 0 and 6 km start and end at the plot's edges, so each reaches farther toward its neighbor
        // than a centered label does. No two labels overlap at any width, as the marks draw closer.
        for (var width = 420; width >= 180; width -= 6)
        {
            await page.SetViewportSizeAsync(width, 800);
            var labels = await ShownPlaceLabelsAsync(chart);
            Assert.True(labels.Count >= 1, $"No label shows at {width} pixels.");
            Assert.All(labels.Zip(labels.Skip(1)), pair => Assert.True(pair.Second[0] >= pair.First[1],
                $"At {width} pixels a label starts at {pair.Second[0]}, before the one before it ends at "
                + $"{pair.First[1]}."));
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScaleLabels_ShouldNotOverlap_WhenOnlyTheTwoOnThePlotsEdgesShow(string browser)
    {
        var page = await OpenAsync(browser, "/chart-scale");
        var chart = Chart(page, "Snowfall by year");
        await Expect(chart.Locator(".tb-chart__x > span")).ToHaveTextAsync(["2020", "2021", "2022"]);

        // The middle label goes first as the chart narrows, and the two on the edges reach toward each other.
        for (var width = 300; width >= 96; width -= 4)
        {
            await page.SetViewportSizeAsync(width, 600);
            var labels = await ShownPlaceLabelsAsync(chart);
            Assert.All(labels.Zip(labels.Skip(1)), pair => Assert.True(pair.Second[0] >= pair.First[1],
                $"At {width} pixels a label starts at {pair.Second[0]}, before the one before it ends at "
                + $"{pair.First[1]}."));
        }
    }

    // Where each scatter series' middle mark is drawn, and where its point says it is, in the page's pixels.
    private const string MiddleMarks = """
        plot => {
            const box = plot.getBoundingClientRect();
            return [...plot.querySelectorAll('g[data-series]')].map(series => {
                const mark = series.children[1].getBoundingClientRect();
                const [x, y] = series.dataset.points.split(' ')[1].split(',');
                return [mark.left + mark.width / 2, mark.top + mark.height / 2,
                    box.left + box.width * x / 10000, box.top + box.height * y / 10000, mark.width];
            });
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scatter_ShouldDrawEachSeriesMarksInItsOwnShapeOnItsPoints_WhenDrawn(string browser)
    {
        var page = await OpenAsync(browser, "/chart-scale");
        var plot = Chart(page, "Four shapes").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");

        // A circle, a square, a diamond and a ring, each centered on its point: a square is given by its corner and
        // moved by the stylesheet, and a diamond is a square turned, so it is wider.
        var marks = await plot.EvaluateAsync<double[][]>(MiddleMarks);
        Assert.Equal(4, marks.Length);
        Assert.All(marks, mark =>
        {
            Assert.InRange(mark[0] - mark[2], -0.75, 0.75);
            Assert.InRange(mark[1] - mark[3], -0.75, 0.75);
        });
        Assert.InRange(marks[2][4] - marks[1][4], 2, 4.5);
        await Expect(plot.Locator(".tb-chart__lines path")).ToHaveCountAsync(0);

        // A click on a mark picks its point, and the keys move between a series' marks.
        await page.Mouse.ClickAsync((float)marks[2][0], (float)marks[2][1]);
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Hail 2021 80");
        await plot.Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("2021, Rain: 180, 2 of 3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scatter_ShouldPickTheMarkUnderThePointer_WhenTwoMarksShareASpotAlongTheChart(string browser)
    {
        var page = await OpenAsync(browser, "/chart-scale");
        var chart = Chart(page, "Two in a year");
        var plot = chart.Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await plot.ScrollIntoViewIfNeededAsync();

        // Both of 2020's readings are at the plot's left edge, where the nearest place along the chart is the first,
        // so picking the second needs its mark.
        var second = plot.Locator("circle.tb-chart__marker").Nth(1);
        await second.HoverAsync();
        await Expect(chart.Locator(".tb-chart__tooltip-value")).ToHaveTextAsync("120");
        await second.ClickAsync();

        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Snow 2020 120");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scatter_ShouldKeepItsShapes_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/chart-scale", new() { ForcedColors = ForcedColors.Active });
        var (text, surface) = (await SystemColorAsync(page, "CanvasText"), await SystemColorAsync(page, "Canvas"));
        var series = Chart(page, "Four shapes").Locator("[data-part=plot] g[data-series]");

        await Expect(series).ToHaveCountAsync(4);
        await Expect(series.Nth(0).Locator("circle").First).ToHaveCSSAsync("fill", text);
        await Expect(series.Nth(1).Locator("rect").First).ToHaveCSSAsync("fill", text);
        await Expect(series.Nth(2).Locator("rect").First).ToHaveCSSAsync("rotate", "45deg");
        // The ring is the surface's color with the text color around it.
        await Expect(series.Nth(3).Locator("circle").First).ToHaveCSSAsync("fill", surface);
        await Expect(series.Nth(3).Locator("circle").First).ToHaveCSSAsync("stroke", text);
        // The legend's keys are drawn as their series' marks are.
        var keys = Chart(page, "Four shapes").Locator("[data-part=legend] svg > *");
        await Expect(keys.Nth(1)).ToHaveCSSAsync("fill", text);
        await Expect(keys.Nth(3)).ToHaveCSSAsync("fill", surface);
        await Expect(keys.Nth(3)).ToHaveCSSAsync("stroke", text);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tone_ShouldColorASeriesAndSingleMarksAndTheirTooltipKeys_WhenGiven(string browser)
    {
        var page = await OpenAsync(browser, "/chart-tone");
        var chart = Chart(page, "River level");
        var plot = chart.Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var danger = await SystemColorAsync(page, "var(--tb-color-danger-text)");
        var info = await SystemColorAsync(page, "var(--tb-color-info-text)");
        var first = await SystemColorAsync(page, "var(--tb-chart-series-1)");
        var bars = plot.Locator("g[data-series='Level'] rect");
        var keys = chart.Locator(".tb-chart__tooltip-key");

        // Only Wednesday's level is above the limit. The rain's line and its legend key have the series' tone.
        await Expect(bars.Nth(2)).ToHaveCSSAsync("fill", danger);
        await Expect(bars.Nth(0)).ToHaveCSSAsync("fill", first);
        await Expect(plot.Locator("path[data-series='Rain']")).ToHaveCSSAsync("stroke", info);
        await Expect(chart.Locator("[data-part=legend] line")).ToHaveCSSAsync("stroke", info);
        var helper = page.Tb().Chart("River level");
        Assert.Equal((null, Tone.Danger, Tone.Info), (await helper.ToneAsync("Level", "Mon"),
            await helper.ToneAsync("Level", "Wed"), await helper.ToneAsync("Rain", "Mon")));

        // A tooltip's key is the color of the mark it stands for.
        await bars.Nth(2).HoverAsync();
        await Expect(keys.Nth(0)).ToHaveCSSAsync("background-color", danger);
        await Expect(keys.Nth(1)).ToHaveCSSAsync("background-color", info);
        await bars.Nth(0).HoverAsync();
        await Expect(keys.Nth(0)).ToHaveCSSAsync("background-color", first);

        // A lower limit gives Monday and Tuesday the danger tone too, and the tooltip follows.
        await page.GetByRole(AriaRole.Button, new() { Name = "Lower the limit" }).ClickAsync();
        await Expect(bars.Nth(0)).ToHaveCSSAsync("fill", danger);
        await bars.Nth(0).HoverAsync();
        await Expect(keys.Nth(0)).ToHaveCSSAsync("background-color", danger);

        // A new tone for the series changes only its class, and the tooltip follows that too.
        var warning = await SystemColorAsync(page, "var(--tb-color-warning-text)");
        await page.GetByRole(AriaRole.Button, new() { Name = "Warn of rain" }).ClickAsync();
        await Expect(plot.Locator("path[data-series='Rain']")).ToHaveCSSAsync("stroke", warning);
        await bars.Nth(0).HoverAsync();
        await Expect(keys.Nth(1)).ToHaveCSSAsync("background-color", warning);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemTone_ShouldWinOverItsSeriesColorAndTone_WhenASeriesHasAllThree(string browser)
    {
        var page = await OpenAsync(browser, "/chart-tone");
        var bars = Chart(page, "All three").Locator("[data-part=plot] rect");

        // The series' color wins over its tone, and Wednesday's own tone over both.
        await Expect(bars.Nth(0)).ToHaveCSSAsync("fill", "rgb(102, 51, 153)");
        await Expect(bars.Nth(2)).ToHaveCSSAsync("fill", await SystemColorAsync(page, "var(--tb-color-danger-text)"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Series_ShouldDifferWithoutColor_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/lines", new() { ForcedColors = ForcedColors.Active });
        var text = await SystemColorAsync(page, "CanvasText");
        var lines = Chart(page, "Trail temperature").Locator("[data-part=plot] .tb-chart__line");

        await Expect(lines).ToHaveCountAsync(2);
        await Expect(lines.First).ToHaveCSSAsync("stroke", text);
        await Expect(lines.Last).ToHaveCSSAsync("stroke", text);
        await Expect(lines.First).ToHaveCSSAsync("stroke-dasharray", "none");
        await Expect(lines.Last).Not.ToHaveCSSAsync("stroke-dasharray", "none");
        // The legend's keys are drawn as their series' lines are, so a reader can tell which is which.
        var keys = Chart(page, "Trail temperature").Locator("[data-part=legend] line");
        Assert.Equal(await lines.EvaluateAllAsync<string[]>(Dashes), await keys.EvaluateAllAsync<string[]>(Dashes));

        await page.GotoAsync(new Uri(new Uri(page.Url), "/examples/chart/stacking").ToString());
        await Expect(Chart(page, "Passes sold by season").Locator("[data-part=plot]"))
            .ToHaveAttributeAsync("data-ready", "");
        var bars = await Chart(page, "Passes sold by season").Locator("g[data-series]")
            .EvaluateAllAsync<string[]>(FillsAndDashes);

        Assert.Equal(3, bars.Distinct().Count());
        Assert.StartsWith(text, bars[0]);
        Assert.Equal(bars, await Chart(page, "Passes sold by season").Locator("[data-part=legend] svg")
            .EvaluateAllAsync<string[]>(FillsAndDashes));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveBetweenNamedPoints_WhenThePlotHasFocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/lines");
        var chart = Chart(page, "Trail temperature");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        var focused = page.Locator(":focus");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");

        // The plot is one tab stop, on its first point until another has been visited.
        await Expect(plot.Locator("[tabindex='0']")).ToHaveCountAsync(1);
        await plot.Locator("[tabindex='0']").FocusAsync();
        await Expect(focused).ToHaveRoleAsync(AriaRole.Img);
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 1, Summit: 14, 1 of 10");
        await Expect(tooltip).ToContainTextAsync("Jul 1");

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 2, Summit: 15, 2 of 10");
        await Expect(tooltip).ToContainTextAsync("Jul 2");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 2, Valley: 24, 2 of 10");
        await page.Keyboard.PressAsync("End");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 10, Valley: 26, 10 of 10");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 10, Valley: 26, 10 of 10");
        await page.Keyboard.PressAsync("Home");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 1, Valley: 22, 1 of 10");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 1, Summit: 14, 1 of 10");
        await Expect(plot.Locator("[tabindex='0']")).ToHaveCountAsync(1);

        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToBeHiddenAsync();
        await Expect(focused).ToHaveRoleAsync(AriaRole.Img);

        // The point focus left is no longer an image of its own.
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 2, Summit: 15, 2 of 10");
        await Expect(plot.GetByRole(AriaRole.Img)).ToHaveCountAsync(2);

        // The next tab stop after the plot is the data table's disclosure, and Shift+Tab comes back to the point last
        // visited, which is still the plot's one tab stop.
        await page.Keyboard.PressAsync("Tab");
        await Expect(focused).ToHaveTextAsync("Data table");
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(focused).ToHaveAccessibleNameAsync("Jul 2, Summit: 15, 2 of 10");
        await Expect(plot.Locator("[tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldSwapLeftAndRight_WhenTheChartRunsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/lines");
        await page.EvaluateAsync("() => { document.documentElement.dir = 'rtl'; }");
        var plot = Chart(page, "Trail temperature").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await plot.Locator("[tabindex='0']").FocusAsync();
        var first = await page.Locator(":focus").BoundingBoxAsync();

        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Jul 2, Summit: 15, 2 of 10");
        var second = await page.Locator(":focus").BoundingBoxAsync();
        Assert.True(second!.X < first!.X, $"The second point is at {second.X}, and the first at {first.X}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldStepOverAGap_WhenASeriesHasNoValueAtAPlace(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/gaps");
        var plot = Chart(page, "Snow depth at the hut").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await plot.Locator("[tabindex='0']").FocusAsync();
        var focused = page.Locator(":focus");
        await Expect(focused).ToHaveAccessibleNameAsync("Mon, Measured: 62, 1 of 7");

        // The forecast has no value on Wednesday, and nothing was measured on Thursday.
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync("Wed, Measured: 51, 3 of 7");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(focused).ToHaveAccessibleNameAsync("Wed, Measured: 51, 3 of 7");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync("Fri, Measured: 40, 5 of 7");
        await Expect(plot.Locator("[data-part=tooltip]")).ToContainTextAsync("Forecast43");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldShowEverySeriesValueAtThePlace_WhenThePointerIsOverThePlot(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/gaps");
        var chart = Chart(page, "Snow depth at the hut");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        // Thursday is the fourth of seven places, and has a forecast but no measurement.
        await page.Mouse.MoveAsync(box!.X + box.Width * 3.5f / 7, box.Y + 10);
        await Expect(tooltip).ToBeVisibleAsync();
        await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Thu");
        await Expect(tooltip.Locator(".tb-chart__tooltip-row")).ToHaveTextAsync(["MeasuredNo value", "Forecast48"]);
        var line = await plot.Locator(".tb-chart__crosshair").BoundingBoxAsync();
        Assert.InRange(line!.X - (box.X + box.Width * 3.5f / 7), -1.5, 1.5);

        await page.Mouse.MoveAsync(box.X + box.Width * 0.5f / 7, box.Y + 10);
        await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Mon");

        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height + 80);
        await Expect(tooltip).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldKeepItsPlace_WhenThePointerRestsAndThenGoesOntoIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/gaps");
        var chart = Chart(page, "Snow depth at the hut");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        var place = tooltip.Locator(".tb-chart__tooltip-place");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();
        async Task MoveAsync(float x, float y, int steps) => await page.Mouse.MoveAsync(x, y, new() { Steps = steps });
        float At(double day) => box!.X + box.Width * (float)day / 7;
        var low = box!.Y + box.Height * 0.9f;

        // A pointer that has rested on a day and then goes on along the days changes the tooltip at each.
        await MoveAsync(At(0.5), low, 1);
        await Expect(place).ToHaveTextAsync("Mon");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        await MoveAsync(At(1.5), low, 5);
        await Expect(place).ToHaveTextAsync("Tue", new() { Timeout = 400 });

        // Once Monday has shown for a moment, the pointer passes over another day on its way to the tooltip, which
        // stays as it is for as long as the pointer is on it.
        await MoveAsync(At(0.5), low, 5);
        await Expect(place).ToHaveTextAsync("Mon");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        var shown = await tooltip.BoundingBoxAsync();
        await MoveAsync(shown!.X + shown.Width - 4, shown.Y + shown.Height / 2, 10);
        await Task.Delay(700, TestContext.Current.CancellationToken);
        Assert.Equal("Mon", await place.TextContentAsync());
        Assert.InRange(shown.X + shown.Width - 4, At(1), At(7));

        // Off the tooltip, the pointer shows the day it is at again, here the one right below.
        var tuesday = At(1) + 10;
        Assert.InRange(tuesday, shown.X, shown.X + shown.Width);
        await MoveAsync(tuesday, shown.Y + shown.Height / 2, 5);
        await MoveAsync(tuesday, shown.Y + shown.Height + 30, 5);
        await Expect(place).ToHaveTextAsync("Tue", new() { Timeout = 400 });

        // A short move onto the next day shows that day, though it could also be the start of a way to the tooltip.
        await MoveAsync(At(1) - 1, low, 5);
        await Expect(place).ToHaveTextAsync("Mon");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        await MoveAsync(At(1) + 2, low, 1);
        await Expect(place).ToHaveTextAsync("Tue", new() { Timeout = 400 });

        // A pointer that stops short of the tooltip goes back to showing the day it is at.
        await MoveAsync(At(0.5), low, 5);
        await Expect(place).ToHaveTextAsync("Mon");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        shown = await tooltip.BoundingBoxAsync();
        var (endX, endY) = (At(2.5), shown!.Y + shown.Height);
        await MoveAsync(At(0.5) + (endX - At(0.5)) * 0.6f, low + (endY - low) * 0.6f, 5);
        await Expect(place).ToHaveTextAsync("Tue");

        // The pointer can also go onto a tooltip that the keys show, coming from outside the chart.
        await MoveAsync(box.X + box.Width / 2, box.Y + box.Height + 80, 1);
        await Expect(tooltip).ToBeHiddenAsync();
        await plot.Locator("[tabindex='0']").FocusAsync();
        await Expect(place).ToHaveTextAsync("Mon");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        shown = await tooltip.BoundingBoxAsync();
        await MoveAsync(shown!.X + shown.Width - 4, shown.Y + shown.Height / 2, 10);
        await Task.Delay(700, TestContext.Current.CancellationToken);
        Assert.Equal("Mon", await place.TextContentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldLetAPressGoToTheBarUnderIt_WhenThePointerIsOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/click");
        var plot = Chart(page, "Rescues by month").Locator("[data-part=plot]");
        var tooltip = plot.Locator("[data-part=tooltip]");
        var place = tooltip.Locator(".tb-chart__tooltip-place");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        // Narrow enough for June's tooltip to reach over July's place.
        await page.SetViewportSizeAsync(480, 800);
        var box = await plot.BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width * 1.5f / 5, box.Y + box.Height - 10);
        await Expect(place).ToHaveTextAsync("Jun");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        var value = await tooltip.Locator(".tb-chart__tooltip-value").BoundingBoxAsync();
        var x = value!.X + value.Width - 1;
        Assert.InRange(x, box.X + box.Width * 2 / 5, box.X + box.Width * 3 / 5);
        await page.Mouse.MoveAsync(x, value.Y + value.Height / 2, new() { Steps = 5 });
        await Expect(tooltip).ToHaveAttributeAsync("data-held", "");

        // A person's press lasts for several frames.
        await page.Mouse.DownAsync();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        await page.Mouse.UpAsync();

        await Expect(page.GetByText("Jul: 9 rescues, most of them on July 4.")).ToBeVisibleAsync();
        await Expect(place).ToHaveTextAsync("Jul");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldFollowNewData_WhenThePointerStaysOnTheChart(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        var plot = Chart(page, "Visits").Locator("[data-part=plot]");
        var tooltip = plot.Locator("[data-part=tooltip]");
        var place = tooltip.Locator(".tb-chart__tooltip-place");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        // Monday goes, and the pointer is then on Sunday.
        await page.GetByRole(AriaRole.Button, new() { Name = "Two days" }).FocusAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width * 0.83f, box.Y + box.Height / 2);
        await Expect(place).ToHaveTextAsync("Mon");
        await page.Keyboard.PressAsync("Enter");
        await Expect(place).ToHaveTextAsync("Sun");

        // A tooltip the pointer is on keeps its place, and shows the new value.
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height + 80);
        await Expect(tooltip).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Quiet Saturday" }).FocusAsync();
        await page.Mouse.MoveAsync(box.X + box.Width * 0.25f, box.Y + box.Height - 10);
        await Expect(place).ToHaveTextAsync("Sat");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        var shown = await tooltip.BoundingBoxAsync();
        await page.Mouse.MoveAsync(shown!.X + shown.Width / 2, shown.Y + shown.Height / 2, new() { Steps = 5 });
        await Expect(tooltip).ToHaveAttributeAsync("data-held", "");
        await page.Keyboard.PressAsync("Enter");
        await Expect(tooltip.Locator(".tb-chart__tooltip-value")).ToHaveTextAsync(["2", "4"]);
        await Expect(place).ToHaveTextAsync("Sat");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldGoAlongWithItsPlace_WhenTheDataMovesOnWhileThePointerIsOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        var plot = Chart(page, "Visits").Locator("[data-part=plot]");
        var tooltip = plot.Locator("[data-part=tooltip]");
        var place = tooltip.Locator(".tb-chart__tooltip-place");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Next day" }).FocusAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width * 0.6f, box.Y + box.Height - 10);
        await Expect(place).ToHaveTextAsync("Sun");
        await Task.Delay(400, TestContext.Current.CancellationToken);
        var shown = await tooltip.BoundingBoxAsync();
        await page.Mouse.MoveAsync(shown!.X + shown.Width / 2, shown.Y + shown.Height / 2, new() { Steps = 5 });
        await Expect(tooltip).ToHaveAttributeAsync("data-held", "");

        await page.Keyboard.PressAsync("Enter");

        // Sunday was the second of three days and is now the first.
        await Expect(plot.Locator("[data-series]").First).ToHaveAttributeAsync("data-values", "8\n0\n3");
        await Expect(place).ToHaveTextAsync("Sun");
        await Expect(tooltip).ToHaveAttributeAsync("data-held", "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Point_ShouldTellTheApp_WhenClickedOrChosenWithTheKeys(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/click");
        var plot = Chart(page, "Rescues by month").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        // July is the third of five places; a click anywhere over it picks its bar.
        await page.Mouse.ClickAsync(box!.X + box.Width * 2.5f / 5, box.Y + 10);
        await Expect(page.GetByText("Jul: 9 rescues, most of them on July 4.")).ToBeVisibleAsync();

        await plot.Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByText("Sep: 3 rescues, most of them on September 6.")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("Space");
        await Expect(page.GetByText("May: 2 rescues, most of them on May 24.")).ToBeVisibleAsync();

        // A screen reader's click on the point that has focus has no position, and picks that point.
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Locator(":focus").EvaluateAsync("point => point.click()");
        await Expect(page.GetByText("Jun: 5 rescues, most of them on June 14.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Point_ShouldBeTheBarUnderThePointer_WhenBarsStandSideBySide(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        var plot = Chart(page, "Visits").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        // Low inside Saturday's tall evening bar, where the short morning bar's end is the nearer of the two.
        await page.Mouse.ClickAsync(box!.X + box.Width * 0.225f, box.Y + box.Height * 0.95f);
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Evening Sat 10");

        // Over the morning bar's column but above the bar, which no mark is under: the nearest end is its own.
        await page.Mouse.ClickAsync(box.X + box.Width * 0.108f, box.Y + box.Height * 0.4f);
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Morning Sat 2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Point_ShouldBeTheBandUnderThePointer_WhenAreasAreStacked(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        await ClickLowInTheEveningAsync(page, "Parts of the day");

        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Evening Sat 10");

        // The morning's points are on the edge of the evening's band, and a click on one picks it.
        await page.Tb().Chart("Parts of the day").ClickPointAsync("Morning", "Sun");
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Morning Sun 8");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Point_ShouldBeTheBandUnderThePointer_WhenColorsAreForcedAndFillsAreNotPainted(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click", new() { ForcedColors = ForcedColors.Active });
        await ClickLowInTheEveningAsync(page, "Parts of the day");

        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Evening Sat 10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Point_ShouldBeTheNearest_WhenAreasOverlap(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");

        // The evening's fill is under the pointer, which passes through it to the nearest point.
        await ClickLowInTheEveningAsync(page, "Each from zero");
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Morning Sat 2");

        // Sunday's evening point is inside the morning's fill, and Saturday's morning point inside the evening's.
        await page.Tb().Chart("Each from zero").ClickPointAsync("Evening", "Sun");
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Evening Sun 3");
        await page.Tb().Chart("Each from zero").ClickPointAsync("Morning", "Sat");
        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Morning Sat 2");
        // A line takes no click for itself, so the nearest point is the rule in every browser.
        await Expect(Chart(page, "Each from zero").Locator("path[data-series]").First)
            .ToHaveCSSAsync("pointer-events", "none");
    }

    // Clicks above the morning's line on Saturday, a sixth of the way from it to the evening's line, so the morning's
    // is the nearer line, and just right of Saturday's points, where the areas start.
    private async Task ClickLowInTheEveningAsync(IPage page, string title)
    {
        var plot = Chart(page, title).Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await plot.ScrollIntoViewIfNeededAsync();
        var box = await plot.BoundingBoxAsync();
        // Where each area's line is on Saturday, the first of three places, as shares of the plot's height.
        var lines = await plot.Locator("path[data-series]").EvaluateAllAsync<double[]>(
            "lines => lines.map(line => line.dataset.points.split(' ')[0].split(',')[1] / 10000)");
        var low = lines[0] - (lines[0] - lines[1]) / 6;
        await page.Mouse.ClickAsync(box!.X + box.Width * 0.2f, box.Y + box.Height * (float)low);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Area_ShouldBeFilledFromItsLineDownToZero_WhenDrawn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/area");
        var plot = Chart(page, "Hikers on the ridge trail").Locator("[data-part=plot]");
        var fill = plot.Locator(".tb-chart__area");

        await Expect(fill).ToHaveCSSAsync("fill-opacity", "0.2");
        await Expect(fill).Not.ToHaveCSSAsync("fill", "none");
        var (box, filled, line) = (await plot.BoundingBoxAsync(), await fill.BoundingBoxAsync(),
            await plot.Locator("path[data-series]").BoundingBoxAsync());
        // The axis starts at zero, which is the plot's bottom edge, and the fill ends there.
        Assert.InRange(filled!.Y + filled.Height - (box!.Y + box.Height), -1.5, 1.5);
        // The line's box has half the line's thickness around it, and the fill's doesn't.
        Assert.InRange(filled.Y - line!.Y, -0.5, 2.5);
        Assert.InRange(filled.Width - line.Width, -3, 0.5);
        // The fills' drawing ends at the plot's edge, for an axis that starts above zero.
        await Expect(plot.Locator("svg.tb-chart__fills")).ToHaveCSSAsync("overflow", "hidden");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Area_ShouldKeepItsLineAndLoseItsFill_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/stacked-areas",
            new() { ForcedColors = ForcedColors.Active });
        var text = await SystemColorAsync(page, "CanvasText");
        var chart = Chart(page, "Trail work hours by crew");
        var lines = chart.Locator("[data-part=plot] path[data-series]");

        await Expect(lines).ToHaveCountAsync(3);
        await Expect(chart.Locator("[data-part=plot] .tb-chart__area").First).ToHaveCSSAsync("fill", "none");
        await Expect(lines.First).ToHaveCSSAsync("stroke", text);
        await Expect(lines.Nth(1)).Not.ToHaveCSSAsync("stroke-dasharray", "none");
        // The legend's keys are drawn the same way: a line with its series' dashes, and no fill.
        var keys = chart.Locator("[data-part=legend] svg");
        await Expect(keys.Locator(".tb-chart__area").First).ToHaveCSSAsync("fill", "none");
        await Expect(keys.Locator("line").Nth(1)).Not.ToHaveCSSAsync("stroke-dasharray", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClickPointAsync_ShouldPickThePoint_WhenItIsOnThePlotsBottomEdge(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");

        // Monday's morning bar has no height, so its point is on the plot's bottom edge, where the click lands on the
        // grid line drawn there.
        await page.Tb().Chart("Visits").ClickPointAsync("Morning", "Mon");

        await Expect(page.GetByTestId("picked")).ToHaveTextAsync("Morning Mon 0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Points_ShouldFollowTheData_WhenTheItemsChange(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        var plot = Chart(page, "Visits").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await plot.Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Mon, Morning: 0, 3 of 3");

        // Monday goes, so the tab stop goes back to the first point, which is now one of two.
        await page.GetByRole(AriaRole.Button, new() { Name = "Two days" }).ClickAsync();
        await Expect(plot.Locator("[tabindex='0']")).ToHaveAccessibleNameAsync("Sat, Morning: 2, 1 of 2");

        // With nothing to draw, the plot has no tab stop and nothing named.
        await page.GetByRole(AriaRole.Button, new() { Name = "No days" }).ClickAsync();
        await Expect(plot).ToContainTextAsync("No data");
        await Expect(plot.Locator("[tabindex], [role]")).ToHaveCountAsync(0);
        await Expect(plot.Locator("[data-part=tooltip]")).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldHideTheTooltipAndLeaveTheDialogOpen_WhenTheChartIsInADialog(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open trend" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trend" });
        var chart = Chart(page, "Evenings and mornings");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        var note = dialog.GetByRole(AriaRole.Button, new() { Name = "Note" });
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");

        // The line is given before the bars, and comes first for the keys and in the tooltip as it does in the legend.
        await plot.Locator("[tabindex='0']").FocusAsync();
        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Sat, Evening: 10, 1 of 3");
        await Expect(tooltip.Locator(".tb-chart__tooltip-name")).ToHaveTextAsync(["Evening", "Morning"]);
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Sat, Morning: 2, 1 of 3");

        // If Escape closed the dialog, the click on its Note button below would fail.
        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToBeHiddenAsync();
        await note.ClickAsync();
        await Expect(dialog.GetByTestId("noted")).ToHaveTextAsync("1");

        // With focus elsewhere in the dialog, Escape hides the tooltip the pointer shows, and the next one closes the
        // dialog.
        var box = await plot.BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + 10);
        await Expect(tooltip).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToBeHiddenAsync();
        await note.ClickAsync();
        await Expect(dialog.GetByTestId("noted")).ToHaveTextAsync("2");
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldCancelAnEditFirst_WhenThePointerRestsOnAChartInTheSameDialog(string browser)
    {
        var page = await OpenAsync(browser, "/chart-click");
        await page.GetByRole(AriaRole.Button, new() { Name = "Open trend" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Trend" });
        var chart = Chart(page, "Evenings and mornings");
        var plot = chart.Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var name = page.Tb().InPlaceEditor("Trend name");
        await name.EditAsync();
        var box = await plot.BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + 10);
        await Expect(chart.Locator("[data-part=tooltip]")).ToBeVisibleAsync();

        // The field being edited hears Escape before the chart and the dialog do, and keeps it.
        await page.Keyboard.PressAsync("Escape");

        await Expect(name.Element.Locator("[data-part=editor]")).ToHaveCountAsync(0);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Note" }).ClickAsync();
        await Expect(dialog.GetByTestId("noted")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SplitSeries_ShouldDrawALineForEachTrailAndHideOne_WhenItsLegendButtonIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/split");
        var chart = page.Tb().Chart("Hikers a day by trail");
        var lines = chart.Element.Locator("path.tb-chart__line[data-series]");

        Assert.Equal(["Ridge", "Lake", "Summit"], await chart.SeriesAsync());
        await Expect(lines).ToHaveCountAsync(3);
        Assert.Equal("", await chart.ValueAsync("Lake", "Wed"));

        await chart.HideSeriesAsync("Lake");
        await Expect(lines).ToHaveCountAsync(2);
        Assert.True(await chart.IsSeriesHiddenAsync("Lake"));
        await chart.ShowSeriesAsync("Lake");
        await Expect(lines).ToHaveCountAsync(3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Legend_ShouldHideAndShowASeries_WhenItsButtonIsPressedWithTheKeys(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/lines");
        var chart = Chart(page, "Trail temperature");
        var plot = chart.Locator("[data-part=plot]");
        var summit = chart.GetByRole(AriaRole.Button, new() { Name = "Summit" });
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await Expect(summit).ToHaveAttributeAsync("aria-pressed", "true");

        // The tab stop is put on a point of the second series.
        await plot.Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Jul 2, Valley: 24, 2 of 10");

        await summit.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(summit).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(summit).ToBeFocusedAsync();
        // The entry is struck through, so it doesn't differ from the others by color alone.
        await Expect(summit).ToHaveCSSAsync("text-decoration-line", "line-through");
        await Expect(plot.Locator("path[data-series]")).ToHaveCountAsync(1);
        await Expect(chart.GetByRole(AriaRole.Img, new() { Name = "Line chart: Valley", Exact = true }))
            .ToBeVisibleAsync();
        // The valley alone starts the axis at 20, where the two together started it at 10.
        await Expect(chart.Locator(".tb-chart__y > span:not(.tb-chart__y-sizer)").First).ToHaveTextAsync("20");
        // The tab stop stays with its own series, and the tooltip lists only the series that shows.
        await Expect(plot.Locator("[tabindex='0']")).ToHaveAccessibleNameAsync("Jul 2, Valley: 24, 2 of 10");
        var box = await plot.BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + 10);
        await Expect(chart.Locator(".tb-chart__tooltip-name")).ToHaveTextAsync(["Valley"]);

        await page.Keyboard.PressAsync("Space");

        await Expect(summit).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(summit).ToHaveCSSAsync("text-decoration-line", "none");
        await Expect(plot.Locator("path[data-series]")).ToHaveCountAsync(2);
        await Expect(plot.Locator("[tabindex='0']")).ToHaveAccessibleNameAsync("Jul 2, Valley: 24, 2 of 10");

        // Tab goes on to the next legend button. Hiding the series the tab stop is on sends it to the first point.
        var valley = chart.GetByRole(AriaRole.Button, new() { Name = "Valley" });
        await page.Keyboard.PressAsync("Tab");
        await Expect(valley).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(valley).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(plot.Locator("[tabindex='0']")).ToHaveAccessibleNameAsync("Jul 1, Summit: 14, 1 of 10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldHideTheSeriesOnceInteractive_WhenThePageIsStillPrerendered(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/examples/chart/lines");
        var chart = page.Tb().Chart("Trail temperature");

        var hiding = chart.HideSeriesAsync("Summit");
        await page.WaitForTimeoutAsync(300);
        held.SetResult();
        await hiding;

        Assert.True(await chart.IsSeriesHiddenAsync("Summit"));
        await Expect(chart.Element.GetByRole(AriaRole.Button, new() { Name = "Summit" }))
            .ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TooltipText_ShouldShowTheAppsTextForThePoint_WhenThePointerOrTheKeysMove(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/tooltip");
        var chart = Chart(page, "Monthly hikers on each rim");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        var texts = tooltip.Locator(".tb-chart__tooltip-text");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();
        static string Text(int hikers, int aDay) =>
            $"{hikers.ToString("N0", CultureInfo.CurrentCulture)} hikers, about {aDay} a day";

        // July is the third of five places, and May the first.
        await page.Mouse.MoveAsync(box!.X + box.Width * 2.5f / 5, box.Y + 10);
        await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Jul");
        await Expect(texts).ToHaveTextAsync([Text(2760, 89), Text(2130, 69)]);
        await Expect(tooltip.Locator(".tb-chart__tooltip-value")).ToHaveCountAsync(0);
        await page.Mouse.MoveAsync(box.X + box.Width * 0.5f / 5, box.Y + 10);
        await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("May");
        await Expect(texts).ToHaveTextAsync([Text(1240, 40), Text(860, 28)]);
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height + 80);
        await Expect(tooltip).ToBeHiddenAsync();

        // The keys start on May's North rim point, and the point's name and the tooltip follow them.
        await plot.Locator("[tabindex='0']").FocusAsync();
        var focused = page.Locator(":focus");
        await Expect(focused).ToHaveAccessibleNameAsync($"May, North rim: {Text(1240, 40)}, 1 of 5");
        await Expect(texts).ToHaveTextAsync([Text(1240, 40), Text(860, 28)]);
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync($"Jun, North rim: {Text(1980, 66)}, 2 of 5");
        await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Jun");
        await Expect(texts).ToHaveTextAsync([Text(1980, 66), Text(1420, 47)]);
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(focused).ToHaveAccessibleNameAsync($"Jun, South rim: {Text(1420, 47)}, 2 of 5");
        await Expect(tooltip.Locator("[data-active] .tb-chart__tooltip-name")).ToHaveTextAsync("South rim");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TooltipText_ShouldStayAsWrittenInThePointsName_WhenItHasPlaceholders(string browser)
    {
        var page = await OpenAsync(browser, "/chart-tooltip");
        var plot = Chart(page, "River level").Locator("[data-part=plot]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");

        await plot.Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.Locator(":focus")).ToHaveAccessibleNameAsync("Tue, Level: 55 cm, {3} of {4} at $&, 2 of 3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TooltipText_ShouldKeepThePointsValue_WhenItsTextIsNullOrItHasNoValue(string browser)
    {
        var page = await OpenAsync(browser, "/chart-tooltip");
        var chart = Chart(page, "River level");
        var plot = chart.Locator("[data-part=plot]");
        var rows = chart.Locator("[data-part=tooltip] .tb-chart__tooltip-row");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        await plot.Locator("[tabindex='0']").FocusAsync();
        var focused = page.Locator(":focus");

        // On Tuesday the rain has no value, so its row reads "No value" beside the level's text.
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(rows.Nth(0).Locator(".tb-chart__tooltip-text")).ToHaveTextAsync("55 cm, {3} of {4} at $&");
        await Expect(rows.Nth(1).Locator(".tb-chart__tooltip-value")).ToHaveTextAsync("No value");

        // Wednesday's text is null, so its points keep their values, in the tooltip and in their names.
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAccessibleNameAsync("Wed, Level: 70, 3 of 3");
        await Expect(rows.Locator(".tb-chart__tooltip-value")).ToHaveTextAsync(["70", "8"]);
        await Expect(rows.Locator(".tb-chart__tooltip-text")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TooltipText_ShouldSitUnderTheSeriesName_WhenTheChartRunsEitherWay(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/tooltip");
        var plot = Chart(page, "Monthly hikers on each rim").Locator("[data-part=plot]");
        var row = plot.Locator(".tb-chart__tooltip-row").First;
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");

        foreach (var direction in new[] { "ltr", "rtl" })
        {
            await page.EvaluateAsync("direction => { document.documentElement.dir = direction; }", direction);
            await plot.Locator("[tabindex='0']").FocusAsync();
            var name = await row.Locator(".tb-chart__tooltip-name").BoundingBoxAsync();
            var text = await row.Locator(".tb-chart__tooltip-text").BoundingBoxAsync();

            // The text starts where the name does, on the line under it.
            Assert.True(text!.Y >= name!.Y + name.Height - 1, $"The text is at {text.Y}, {direction}.");
            var (start, nameStart) = direction == "ltr" ? (text.X, name.X)
                : (text.X + text.Width, name.X + name.Width);
            Assert.InRange(start - nameStart, -1, 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tooltip_ShouldStayInsideThePlot_WhenThePlotIsNarrow(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/stacking",
            new() { ViewportSize = new() { Width = 320, Height = 800 } });
        var chart = Chart(page, "Passes sold by season");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        // The tooltip is on the side of the line with more room, and its names wrap when that isn't room enough.
        (float Share, string Place)[] spots = [(0.05f, "Spring"), (0.45f, "Summer"), (0.55f, "Fall"), (0.95f, "Winter")];
        foreach (var (share, place) in spots)
        {
            // Off the chart in between, since the tooltip stays while the pointer goes onto it.
            await page.Mouse.MoveAsync(0, 0);
            await Expect(tooltip).ToBeHiddenAsync();
            await page.Mouse.MoveAsync(box!.X + box.Width * share, box.Y + 10);
            await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync(place);
            var shown = await tooltip.BoundingBoxAsync();
            Assert.InRange(shown!.X, box.X - 1, box.X + box.Width);
            Assert.InRange(shown.X + shown.Width, box.X, box.X + box.Width + 1);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tap_ShouldShowTheTooltipAndPickThePoint_WhenThePlotIsTouched(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/click", new() { HasTouch = true });
        var chart = Chart(page, "Rescues by month");
        var plot = chart.Locator("[data-part=plot]");
        var tooltip = chart.Locator("[data-part=tooltip]");
        await Expect(plot).ToHaveAttributeAsync("data-ready", "");
        var box = await plot.BoundingBoxAsync();

        await page.Touchscreen.TapAsync(box!.X + box.Width * 2.5f / 5, box.Y + box.Height / 2);

        await Expect(page.GetByText("Jul: 9 rescues, most of them on July 4.")).ToBeVisibleAsync();
        await Expect(tooltip.Locator(".tb-chart__tooltip-place")).ToHaveTextAsync("Jul");

        // The finger left the plot as it lifted, and the tooltip stays until a tap somewhere else.
        var text = await page.GetByText("Jul: 9 rescues").BoundingBoxAsync();
        await page.Touchscreen.TapAsync(text!.X + 5, text.Y + 5);
        await Expect(tooltip).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Table_ShouldOpenFromTheKeyboard_WhenItsDisclosureHasFocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chart/basic");
        var chart = Chart(page, "Hikers by month");
        await Expect(chart.GetByRole(AriaRole.Table)).ToBeHiddenAsync();

        await chart.Locator("summary").FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(chart.GetByRole(AriaRole.Table, new() { Name = "Hikers by month" })).ToBeVisibleAsync();
        await Expect(chart.GetByRole(AriaRole.Row, new() { Name = "Jul 1,460" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chart_ShouldDrawAndOpenItsTable_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-chart");
        var chart = Chart(page, "Trail temperature");

        var at = await chart.EvaluateAsync<ChartPositions>(Positions);
        var line = await chart.Locator("[data-part=plot] .tb-chart__line").First.BoundingBoxAsync();
        await chart.Locator("summary").ClickAsync();

        Assert.Equal(10, at.Markers.Length);
        Assert.True(at.PlaceLabels.Count(label => label is not null) >= 2);
        Assert.True(line!.Width > 100 && line.Height > 20, $"The line is {line.Width} by {line.Height}.");
        await Expect(chart.GetByRole(AriaRole.Row)).ToHaveCountAsync(11);
    }

    private static async Task<List<double[]>> ShownPlaceLabelsAsync(ILocator chart) =>
        [.. (await chart.EvaluateAsync<ChartPositions>(Positions)).PlaceLabels.OfType<double[]>()
            .OrderBy(label => label[0])];

    // Playwright fills this from the script's answer, which needs a constructor without parameters.
    public sealed class ChartPositions
    {
        public double[] ValueLabels { get; set; } = [];

        public double[] GridLines { get; set; } = [];

        public double[]?[] PlaceLabels { get; set; } = [];

        public double[] Markers { get; set; } = [];
    }
}
