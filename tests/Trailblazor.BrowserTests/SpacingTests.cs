using System.Globalization;

namespace Trailblazor.BrowserTests;

public class SpacingTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Classes_ShouldSpaceOnTheTokenScale_WhenApplied(string browser)
    {
        var page = await OpenAsync(browser, "/spacing");

        await Expect(page.GetByTestId("padded")).ToHaveCSSAsync("padding-left", "16px");
        await Expect(page.GetByTestId("padded")).ToHaveCSSAsync("margin-top", "8px");
        await Expect(page.GetByTestId("row")).ToHaveCSSAsync("column-gap", "24px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StartMargin_ShouldBeOnTheRight_WhenThePageRunsRightToLeft(string browser)
    {
        var page = await OpenAsync(browser, "/spacing");

        await Expect(page.GetByTestId("start-margin")).ToHaveCSSAsync("margin-right", "8px");
        await Expect(page.GetByTestId("start-margin")).ToHaveCSSAsync("margin-left", "0px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Classes_ShouldBeatAComponentsOwnSpacing_WhenPutOnIt(string browser)
    {
        var page = await OpenAsync(browser, "/spacing");

        await Expect(page.GetByTestId("tight")).ToHaveCSSAsync("padding-top", "0px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TextClasses_ShouldAlignTheText_WhenApplied(string browser)
    {
        var page = await OpenAsync(browser, "/spacing");

        await Expect(page.GetByTestId("centered")).ToHaveCSSAsync("text-align", "center");
        // End is on the left on a right-to-left line.
        Assert.True(await page.GetByTestId("ended").EvaluateAsync<bool>(
            "p => { const range = document.createRange(); range.selectNodeContents(p); "
            + "return range.getBoundingClientRect().left - p.getBoundingClientRect().left < 2; }"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StickyClasses_ShouldKeepTheirBarsAtTheEdgesOfTheScrollingBox_WhenItScrolls(string browser)
    {
        var page = await OpenAsync(browser, "/sticky");
        var scroller = page.GetByTestId("scroller");

        await scroller.EvaluateAsync("box => box.scrollTop = box.scrollHeight / 2");

        var box = (await scroller.BoundingBoxAsync())!;
        var top = (await page.GetByText("Trail report").BoundingBoxAsync())!;
        var bottom = (await page.GetByRole(AriaRole.Button, new() { Name = "Send the report" }).BoundingBoxAsync())!;
        Assert.Equal(box.Y, top.Y, tolerance: 1);
        Assert.InRange(bottom.Y + bottom.Height, box.Y + box.Height - bottom.Height, box.Y + box.Height + 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HideClasses_ShouldSwapWhatShowsAtEachBreakpointToken_WhenTheWindowCrossesIt(string browser)
    {
        var page = await OpenAsync(browser, "/hide-by-breakpoint");
        var names = new[] { "sm", "md", "lg", "xl" };
        var widths = await page.EvaluateAsync<string[]>("""
            names => names.map(name =>
                getComputedStyle(document.documentElement).getPropertyValue(`--tb-breakpoint-${name}`))
            """, names);

        for (var index = 0; index < names.Length; index++)
        {
            var width = int.Parse(widths[index].Trim().TrimEnd('p', 'x'), CultureInfo.InvariantCulture);
            var below = Line(page, $"hide-below-{names[index]}");
            var from = Line(page, $"hide-from-{names[index]}");
            await page.SetViewportSizeAsync(width - 1, 600);
            await Expect(below).ToBeHiddenAsync();
            await Expect(from).ToBeVisibleAsync();
            await page.SetViewportSizeAsync(width, 600);
            await Expect(below).ToBeVisibleAsync();
            await Expect(from).ToBeHiddenAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HideClasses_ShouldHideAnElement_WhenItSetsItsOwnDisplay(string browser)
    {
        var page = await OpenAsync(browser, "/hide-by-breakpoint");

        await Expect(page.GetByText("hide-from-md with its own display")).ToBeHiddenAsync();
        await Expect(page.GetByText("hide-from-md on a stack")).ToBeHiddenAsync();
    }

    // Blazor's script never loads, so the page stays as the server prerendered it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HideClasses_ShouldHideTheRightLines_WhenThePageIsNotInteractiveYet(string browser)
    {
        var page = await OpenStaticAsync(browser, "/hide-by-breakpoint",
            new() { ViewportSize = new() { Width = 700, Height = 800 } });
        await page.RouteAsync("**/_framework/blazor.web*.js", route => route.AbortAsync());

        await page.ReloadAsync();

        await Expect(page.Locator("main[data-interactive]")).ToHaveCountAsync(0);
        await Expect(Line(page, "hide-below-sm")).ToBeVisibleAsync();
        await Expect(Line(page, "hide-from-sm")).ToBeHiddenAsync();
        await Expect(Line(page, "hide-below-md")).ToBeHiddenAsync();
        await Expect(Line(page, "hide-from-md")).ToBeVisibleAsync();
    }

    private static ILocator Line(IPage page, string text) => page.GetByText(text, new() { Exact = true });
}
