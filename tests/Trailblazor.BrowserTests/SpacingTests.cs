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
}
