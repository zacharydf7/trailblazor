using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class CollapseTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // Whether the collapse is still animating, checked once rather than retried like Expect.
    private const string Moving = "collapse => collapse.getAnimations().length > 0";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldSlideOnlyWhenMotionIsAllowed_WhenItOpensAndCloses(string browser)
    {
        var moving = await OpenAsync(browser, "/collapse");
        var still = await OpenAsync(browser, "/collapse", new() { ReducedMotion = ReducedMotion.Reduce });
        // The collapse's transitioned properties, their durations and their delays.
        const string Transition = """
            collapse => ['transitionProperty', 'transitionDuration', 'transitionDelay']
                .map(property => getComputedStyle(collapse)[property])
            """;

        var opened = new List<string[]>();
        var closed = new List<string[]>();
        foreach (var page in new[] { moving, still })
        {
            await page.Tb().Button("Details").ClickAsync();
            await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Note" })).ToBeVisibleAsync();
            opened.Add(await Collapse(page).EvaluateAsync<string[]>(Transition));
            await page.Tb().Button("Details").ClickAsync();
            await Expect(Collapse(page)).Not.ToHaveClassAsync(new Regex("tb-collapse--expanded"));
            closed.Add(await Collapse(page).EvaluateAsync<string[]>(Transition));
        }

        Assert.StartsWith("grid-template-rows", opened[0][0]);
        Assert.NotEqual("0s", opened[0][1].Split(", ")[0]);
        // Opening shows the content at once, so it slides into view rather than appearing at the end.
        Assert.All(opened[0][2].Split(", "), delay => Assert.Equal("0s", delay));
        Assert.All(opened[1][1].Split(", "), duration => Assert.Equal("0s", duration));
        // Closing slides too, and hides the content only once the slide is over.
        Assert.NotEqual("0s", closed[0][1].Split(", ")[0]);
        Assert.NotEqual("0s", closed[0][2].Split(", ")[1]);
        Assert.All(closed[1][1].Split(", ").Concat(closed[1][2].Split(", ")), time => Assert.Equal("0s", time));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldMarkItselfOpenOnceItStops_WhenItOpensAndCloses(string browser)
    {
        var page = await OpenAsync(browser, "/collapse");
        var collapse = Collapse(page);

        await page.Tb().Button("Details").ClickAsync();
        await Expect(collapse).ToHaveAttributeAsync("data-state", "open");
        Assert.False(await collapse.EvaluateAsync<bool>(Moving));
        await page.Tb().Button("Details").ClickAsync();

        await Expect(collapse).ToHaveAttributeAsync("data-state", "closed");
        Assert.False(await collapse.EvaluateAsync<bool>(Moving));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldMarkItselfOpenAtOnce_WhenMotionIsReduced(string browser)
    {
        var page = await OpenAsync(browser, "/collapse", new() { ReducedMotion = ReducedMotion.Reduce });
        // Held, so the fallback timer can't be what marks it open.
        await HoldTimersAsync(page);

        await page.Tb().Button("Details").ClickAsync();

        await Expect(Collapse(page)).ToHaveAttributeAsync("data-state", "open");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldKeepItsContentOutOfReach_WhenClosed(string browser)
    {
        var page = await OpenAsync(browser, "/collapse");
        var details = page.Tb().Button("Details");
        await details.ClickAsync();
        await Expect(Collapse(page)).ToHaveAttributeAsync("data-state", "open");

        await details.ClickAsync();
        await Expect(Collapse(page)).ToHaveAttributeAsync("data-state", "closed");
        await details.Element.FocusAsync();
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "After" })).ToBeFocusedAsync();
        // A role query finds only what is in the accessibility tree.
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Note" })).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldMoveFocusToItsButton_WhenItClosesWithFocusInside(string browser)
    {
        var page = await OpenAsync(browser, "/collapse");
        await page.Tb().Button("Details").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Done" }).FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Tb().Button("Details").Element).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.Tb().Button("Details").Element).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldLeaveFocusAlone_WhenItClosesWithFocusOutsideIt(string browser)
    {
        var page = await OpenAsync(browser, "/collapse");
        await page.Tb().Button("Details").ClickAsync();
        var close = page.GetByRole(AriaRole.Button, new() { Name = "Close details" });
        await close.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Tb().Button("Details").Element).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(close).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldMarkItselfOpenOnlyOnceItsLastMoveStops_WhenItIsReversedPartway(string browser)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync(browser, "/collapse");
        // Slow enough that each click lands before the move it reverses has stopped.
        await page.AddStyleTagAsync(new() { Content = ":root { --tb-motion-duration-normal: 2s; }" });
        var collapse = Collapse(page);

        // Open, close and open again, each reversing the move before it.
        for (var click = 0; click < 3; click++)
        {
            await page.Tb().Button("Details").ClickAsync();
            await Expect(collapse).ToHaveAttributeAsync("data-state", click % 2 == 0 ? "opening" : "closing");
        }

        await Expect(collapse).ToHaveAttributeAsync("data-state", "open");
        Assert.False(await collapse.EvaluateAsync<bool>(Moving));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldStopClippingItsContent_WhenItHasOpened(string browser)
    {
        var page = await OpenAsync(browser, "/collapse");
        var content = Collapse(page).Locator("[data-part=content]");
        await Expect(content).ToHaveCSSAsync("overflow-y", "hidden");

        await page.Tb().Button("Details").ClickAsync();

        await Expect(Collapse(page)).ToHaveAttributeAsync("data-state", "open");
        await Expect(content).ToHaveCSSAsync("overflow-y", "visible");
    }

    private static ILocator Collapse(IPage page) => page.Locator("#details");
}
