namespace Trailblazor.BrowserTests;

// Motion is read from the transitions the browser runs, not from pixels.
public class MotionTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // An example and an item in it whose fill changes on hover.
    private static readonly (string Example, string Selector)[] HoverItems =
    [
        ("app-shell", ".tb-nav-menu__link:not(.tb-nav-menu__link--current)"),
        ("segmented-control", ".tb-radio-group--segmented .tb-radio:not(:has(:checked, :disabled))"),
        ("stepper", "button.tb-stepper__header"),
        ("tree-view", ".tb-tree__item:not(.tb-tree__item--selected, [aria-disabled=true])"),
        ("chip", "button.tb-chip__action:not(:disabled)"),
        ("calendar", ".tb-calendar__cell:not(.tb-calendar__cell--selected, [aria-disabled=true], :disabled)"),
        ("accordion", ".tb-accordion__trigger:not(:disabled)"),
    ];

    public static TheoryData<string, string> HoverItemsInEveryBrowser => new(
        from browser in AllBrowsers.Names from item in HoverItems select (browser, item.Example));

    [Theory, MemberData(nameof(HoverItemsInEveryBrowser))]
    public async Task ItemFill_ShouldFadeIn_WhenHovered(string browser, string example)
    {
        var page = await OpenAsync(browser, $"/examples/{example}");
        var item = page.Locator(HoverItems.Single(entry => entry.Example == example).Selector).First;
        await WatchTransitionsAsync(page);

        await item.HoverAsync();

        Assert.True(await RanAsync(item, "background-color"));
    }

    [Theory, MemberData(nameof(HoverItemsInEveryBrowser))]
    public async Task ItemFill_ShouldChangeAtOnce_WhenHoveredWithReducedMotion(string browser, string example)
    {
        var page = await OpenAsync(browser, $"/examples/{example}", new() { ReducedMotion = ReducedMotion.Reduce });
        var item = page.Locator(HoverItems.Single(entry => entry.Example == example).Selector).First;
        await WatchTransitionsAsync(page);

        await item.HoverAsync();

        await Expect(item).Not.ToHaveCSSAsync("background-color", "rgba(0, 0, 0, 0)");
        Assert.False(await RanAsync(item, "background-color", frames: 5));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Segment_ShouldFadeItsFill_WhenChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/segmented-control");
        var hard = page.GetByRole(AriaRole.Radio, new() { Name = "Hard" }).Locator("xpath=..");
        await WatchTransitionsAsync(page);

        await hard.ClickAsync();

        Assert.True(await RanAsync(hard, "background-color"));
        Assert.True(await RanAsync(hard, "color"));
    }

    // Records each transition that starts on the page, with its element and property.
    private static Task WatchTransitionsAsync(IPage page) => page.EvaluateAsync("""
        () => {
            window.tbTransitions = [];
            document.addEventListener('transitionrun',
                event => window.tbTransitions.push([event.target, event.propertyName]), true);
        }
        """);

    // Whether a transition of the property has started on the element, waiting a few frames for the browser to report
    // it, since it reports transitions with the next frame.
    private static Task<bool> RanAsync(ILocator element, string property, int frames = 30) =>
        element.EvaluateAsync<bool>("""
            async (element, [property, frames]) => {
                for (let frame = 0; frame < frames; frame++) {
                    if (window.tbTransitions.some(([target, name]) => target === element && name === property)) {
                        return true;
                    }

                    await new Promise(requestAnimationFrame);
                }

                return false;
            }
            """, new object[] { property, frames });
}
