namespace Trailblazor.BrowserTests;

// The Blazor template's markup in an app that dropped the template's app.css for Trailblazor's stylesheet.
public class TemplateMarkupTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ErrorBar_ShouldStayHiddenUntilBlazorShowsIt_WhenTheAppHasNoRuleForIt(string browser)
    {
        var page = await OpenAsync(browser, "/template-markup");
        var bar = page.Locator("#blazor-error-ui");
        await Expect(bar).ToBeHiddenAsync();

        // Blazor shows the bar after an unhandled error by setting an inline display.
        await bar.EvaluateAsync("bar => bar.style.display = 'block'");

        await Expect(bar).ToBeVisibleAsync();
        Assert.Equal("fixed", await bar.EvaluateAsync<string>("bar => getComputedStyle(bar).position"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Heading_ShouldShowNoFocusRing_WhenFocusOnNavigateFocusesIt(string browser)
    {
        var page = await OpenAsync(browser, "/template-markup");
        // A key press first, so the browser treats the focus as keyboard focus and would ring it.
        await page.Keyboard.PressAsync("Shift");

        // As FocusOnNavigate does: an element that can't take focus gets tabindex="-1", then focus.
        var focus = await page.GetByRole(AriaRole.Heading, new() { Name = "Trails" }).EvaluateAsync<string[]>("""
            heading => {
                heading.tabIndex = -1;
                heading.focus();
                return [String(heading.matches(':focus-visible')), getComputedStyle(heading).outlineStyle];
            }
            """);

        Assert.Equal(["true", "none"], focus);
    }
}
