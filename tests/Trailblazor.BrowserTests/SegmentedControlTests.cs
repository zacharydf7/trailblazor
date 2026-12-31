using System.Text.RegularExpressions;

namespace Trailblazor.BrowserTests;

public class SegmentedControlTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Clear = "rgba(0, 0, 0, 0)";

    private static ILocator Segment(IPage page, string name) =>
        page.GetByRole(AriaRole.Radio, new() { Name = name }).Locator("xpath=..");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldFillTheChosenSegmentAndHideTheRadios_WhenRendered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        await Expect(Segment(page, "Moderate")).Not.ToHaveCSSAsync("background-color", Clear);
        await Expect(Segment(page, "Easy")).ToHaveCSSAsync("background-color", Clear);
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Easy" })).ToHaveCSSAsync("opacity", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldChooseASegment_WhenItIsClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        await Segment(page, "Hard").ClickAsync();

        await Expect(page.GetByText("Showing hard trails.")).ToBeVisibleAsync();
        await Expect(Segment(page, "Hard")).Not.ToHaveCSSAsync("background-color", new Regex(@"(, 0| / 0)\)$"));
        await Expect(Segment(page, "Moderate")).ToHaveCSSAsync("background-color", Clear);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldMoveTheChoice_WhenAnArrowKeyIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Moderate" }).FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByText("Showing hard trails.")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Hard" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldMoveWithLeftToTheNextSegment_WhenTheTextIsRightToLeft(string browser)
    {
        Assert.SkipWhen(browser == "webkit", "WebKit's radios keep Left as the previous option (#1257).");
        var page = await OpenAsync(browser, "/examples/segmented-control");
        await page.EvaluateAsync("() => { document.documentElement.dir = 'rtl'; }");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Moderate" }).FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(page.GetByText("Showing hard trails.")).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByText("Showing moderate trails.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldWrapAround_WhenAnArrowKeyIsPressedAtTheEnd(string browser)
    {
        Assert.SkipWhen(browser == "webkit", "WebKit's radios stop at the ends (#1257).");
        var page = await OpenAsync(browser, "/examples/segmented-control");
        await page.GetByRole(AriaRole.Radio, new() { Name = "Moderate" }).FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(page.GetByText("Showing hard trails.")).ToBeVisibleAsync();

        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(page.GetByText("Showing hard trails.")).ToBeHiddenAsync();
        await Expect(page.GetByRole(AriaRole.Radio).First).ToBeFocusedAsync();
    }

    // A sliding copy under the chosen segment's fill would keep the fill from dimming with the segment.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldDrawNoSlidingFill_WhenTheGroupIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        await page.GetByRole(AriaRole.Radiogroup, new() { Name = "Trail difficulty" }).EvaluateAsync(
            "group => { group.disabled = true; group.classList.add('tb-radio-group--disabled'); }");

        await Expect(Segment(page, "Moderate")).Not.ToHaveCSSAsync("background-color", Clear);
        Assert.Equal("none", await Segment(page, "Moderate").Locator("xpath=..")
            .EvaluateAsync<string>("track => getComputedStyle(track, '::after').content"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldDrawNoSlidingFill_WhenOnlyTheChosenSegmentIsDisabled(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        await page.GetByRole(AriaRole.Radio, new() { Name = "Moderate" }).EvaluateAsync(
            "radio => { radio.disabled = true; radio.parentElement.classList.add('tb-radio--disabled'); }");

        await Expect(Segment(page, "Moderate")).Not.ToHaveCSSAsync("background-color", Clear);
        Assert.Equal("none", await Segment(page, "Moderate").Locator("xpath=..")
            .EvaluateAsync<string>("track => getComputedStyle(track, '::after').content"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldRingTheFocusedSegment_WhenItHasKeyboardFocus(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        // The control is the page's first tab stop, and Tab lands on the chosen segment.
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "Moderate" })).ToBeFocusedAsync();
        await Expect(Segment(page, "Moderate")).ToHaveCSSAsync("outline-style", "solid");
        await Expect(Segment(page, "Easy")).ToHaveCSSAsync("outline-style", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldShadeOnlySegmentsItCanChoose_WhenHovered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");

        await Segment(page, "Overnight").HoverAsync();
        await Expect(Segment(page, "Overnight")).ToHaveCSSAsync("background-color", Clear);

        await Segment(page, "Solo").HoverAsync();
        await Expect(Segment(page, "Solo")).Not.ToHaveCSSAsync("background-color", Clear);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SegmentedControl_ShouldHighlightTheChosenSegment_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control", new() { ForcedColors = ForcedColors.Active });
        var highlight = await SystemColorAsync(page, "Highlight");

        await Expect(Segment(page, "Moderate")).ToHaveCSSAsync("background-color", highlight);
        await Expect(Segment(page, "Easy")).Not.ToHaveCSSAsync("background-color", highlight);
    }
}
