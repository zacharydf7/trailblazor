using System.Globalization;
using Trailblazor.Testing.Playwright;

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

    // Reduced motion zeroes the token every item's fill reads, so one item stands for them all.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ItemFill_ShouldChangeAtOnce_WhenHoveredWithReducedMotion(string browser)
    {
        var page = await OpenAsync(browser, "/examples/app-shell", new() { ReducedMotion = ReducedMotion.Reduce });
        var item = page.Locator(HoverItems[0].Selector).First;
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

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TabLine_ShouldSlideFromTheOldTabToTheNew_WhenAnotherIsSelected(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tabs");
        // A long slide, so a frame in the middle of it is read.
        await page.EvaluateAsync(
            "() => document.documentElement.style.setProperty('--tb-motion-duration-normal', '3s')");

        var (from, to, moved) = await SelectAndWatchAsync(page);

        // Firefox doesn't animate anchored edges, so there the line moves at once.
        if (browser == "firefox")
        {
            Assert.Equal(to, moved, tolerance: 0.5);
            return;
        }

        Assert.True(moved > from && moved < to - 1,
            $"The line was at {moved} in the first frame it moved, not between {from} and {to}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TabLine_ShouldMoveAtOnce_WhenMotionIsReduced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tabs", new() { ReducedMotion = ReducedMotion.Reduce });

        var (_, to, moved) = await SelectAndWatchAsync(page);

        Assert.Equal(to, moved, tolerance: 0.5);
    }

    // Selects Details after Summary and returns where the line started and should end, and where it was in the first
    // frame it moved.
    private static async Task<(double From, double To, double Moved)> SelectAndWatchAsync(IPage page)
    {
        var sections = page.GetByRole(AriaRole.Tablist, new() { Name = "Report sections" });
        var from = await sections.GetByRole(AriaRole.Tab, new() { Name = "Summary" }).ElementHandleAsync();
        var to = sections.GetByRole(AriaRole.Tab, new() { Name = "Details 3" });
        // From the list's padding edge, as the line's left is, and unrounded, unlike offsetLeft.
        var positions = await page.EvaluateAsync<double[]>("""
            tabs => tabs.map(tab => tab.getBoundingClientRect().left
                - tab.parentElement.getBoundingClientRect().left - tab.parentElement.clientLeft)
            """, new[] { from, await to.ElementHandleAsync() });
        var watching = to.EvaluateAsync<double>("""
            async (tab, start) => {
                for (let frame = 0; frame < 600; frame++) {
                    const left = parseFloat(getComputedStyle(tab.parentElement, '::after').left);
                    if (Math.abs(left - start) > 1) {
                        return left;
                    }

                    await new Promise(requestAnimationFrame);
                }

                return -1;
            }
            """, positions[0]);

        await to.ClickAsync();

        return (positions[0], positions[1], await watching);
    }

    public static TheoryData<string, string> PopupsInEveryBrowser => new(
        from browser in AllBrowsers.Names from popup in new[] { "menu", "select" } select (browser, popup));

    [Theory, MemberData(nameof(PopupsInEveryBrowser))]
    public async Task Popup_ShouldStartFaded_WhenItOpens(string browser, string kind)
    {
        var page = await OpenAsync(browser, $"/examples/{kind}");
        await WatchPopupAsync(page, kind);

        await OpenPopupAsync(page, kind);

        var (display, opacity, _) = await FrameAfterAsync(page, "open");
        Assert.NotEqual("none", display);
        Assert.True(double.Parse(opacity, CultureInfo.InvariantCulture) < 1, $"The popup showed at {opacity}.");
    }

    [Theory, MemberData(nameof(PopupsInEveryBrowser))]
    public async Task Popup_ShouldStayShownButInertHiddenAndClosedWhileItFadesOut_WhenEscapeIsPressed(string browser,
        string kind)
    {
        var page = await OpenAsync(browser, $"/examples/{kind}");
        Assert.SkipUnless(await HoldsAFadingPopupAsync(page), "This browser takes a closed popup away at once.");
        var popup = await WatchPopupAsync(page, kind);
        await OpenPopupAsync(page, kind);
        await WaitForFadesAsync(page);
        // A long fade, so the checks below run while it lasts.
        await page.EvaluateAsync("() => document.documentElement.style.setProperty('--tb-motion-duration-fast', '3s')");

        await page.Keyboard.PressAsync("Escape");

        var (display, _, interactivity) = await FrameAfterAsync(page, "closed");
        Assert.NotEqual("none", display);
        Assert.Equal("inert", interactivity);
        Assert.False(await IsOpenAsync(page, kind));
        Assert.Equal(0, await page.GetByRole(Role(kind)).CountAsync());
        await Expect(Trigger(page, kind)).ToBeFocusedAsync();
        Assert.True(await popup.IsVisibleAsync());
        await Expect(popup).ToBeHiddenAsync();
        await OpenPopupAsync(page, kind);
        await Expect(page.GetByRole(Role(kind))).ToHaveCountAsync(1);
    }

    [Theory, MemberData(nameof(PopupsInEveryBrowser))]
    public async Task Popup_ShouldCloseAtOnce_WhenTheBrowserCantHoldItWhileItFades(string browser, string kind)
    {
        var page = await OpenAsync(browser, $"/examples/{kind}");
        Assert.SkipWhen(await HoldsAFadingPopupAsync(page), "This browser holds a closed popup while it fades out.");
        await WatchPopupAsync(page, kind);
        await OpenPopupAsync(page, kind);

        await page.Keyboard.PressAsync("Escape");

        Assert.Equal("none", (await FrameAfterAsync(page, "closed")).Display);
    }

    [Theory, MemberData(nameof(PopupsInEveryBrowser))]
    public async Task Popup_ShouldOpenAndCloseAtOnce_WhenMotionIsReduced(string browser, string kind)
    {
        var page = await OpenAsync(browser, $"/examples/{kind}", new() { ReducedMotion = ReducedMotion.Reduce });
        await WatchPopupAsync(page, kind);

        await OpenPopupAsync(page, kind);
        var opened = await FrameAfterAsync(page, "open");
        await page.Keyboard.PressAsync("Escape");

        Assert.Equal("1", opened.Opacity);
        Assert.Equal("none", (await FrameAfterAsync(page, "closed")).Display);
    }

    private static ILocator Trigger(IPage page, string kind) => kind == "menu"
        ? page.GetByRole(AriaRole.Button, new() { Name = "Actions", Exact = true })
        : page.GetByRole(AriaRole.Combobox, new() { Name = "Shipping" });

    private static AriaRole Role(string kind) => kind == "menu" ? AriaRole.Menu : AriaRole.Listbox;

    private static Task OpenPopupAsync(IPage page, string kind) =>
        kind == "menu" ? page.Tb().Menu("Actions").OpenAsync() : page.Tb().Select("Shipping").OpenAsync();

    private static Task<bool> IsOpenAsync(IPage page, string kind) =>
        kind == "menu" ? page.Tb().Menu("Actions").IsOpenAsync() : page.Tb().Select("Shipping").IsOpenAsync();

    private static Task<bool> HoldsAFadingPopupAsync(IPage page) =>
        page.EvaluateAsync<bool>("() => CSS.supports('overlay', 'auto') && CSS.supports('interactivity', 'inert')");

    // Records the popup's style in the frame after each time it opens or closes, as the user first sees it.
    private static async Task<ILocator> WatchPopupAsync(IPage page, string kind)
    {
        var popup = page.Locator($"[id='{await Trigger(page, kind).GetAttributeAsync("aria-controls")}']");
        await popup.EvaluateAsync("""
            popup => {
                window.tbToggles = [];
                popup.addEventListener('beforetoggle', event => requestAnimationFrame(() => {
                    const style = getComputedStyle(popup);
                    window.tbToggles.push([event.newState, style.display, style.opacity, style.interactivity ?? '']);
                }));
            }
            """);
        return popup;
    }

    private static async Task<(string Display, string Opacity, string Interactivity)> FrameAfterAsync(IPage page,
        string state)
    {
        await page.WaitForFunctionAsync("state => window.tbToggles.some(([toggled]) => toggled === state)", state);
        var frame = await page.EvaluateAsync<string[]>(
            "state => window.tbToggles.find(([toggled]) => toggled === state)", state);
        return (frame[1], frame[2], frame[3]);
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
