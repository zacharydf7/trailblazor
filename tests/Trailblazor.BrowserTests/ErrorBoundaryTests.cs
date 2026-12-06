using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Caught errors in an app that dropped the template's app.css for Trailblazor's stylesheet.
public class ErrorBoundaryTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The box's text, background and start border, and the theme's danger colors read by a probe beside it.
    private const string BoxAndTheme = """
        box => {
            const probe = box.ownerDocument.createElement('div');
            probe.style.background = 'var(--tb-color-danger-subtle)';
            probe.style.color = 'var(--tb-color-danger-text)';
            box.after(probe);
            const style = getComputedStyle(box);
            const theme = getComputedStyle(probe);
            const found = [getComputedStyle(box, '::after').content, style.backgroundColor,
                style.borderInlineStartColor, theme.backgroundColor, theme.color];
            probe.remove();
            return found;
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PlainErrorBoundary_ShouldShowTheFallbackTextInTheDangerColors_WhenItCatchesAnError(string browser)
    {
        var page = await OpenAsync(browser, "/error-boundary");
        var box = page.GetByTestId("plain").Locator(".blazor-error-boundary");
        await Expect(box).ToBeVisibleAsync();

        var found = await box.EvaluateAsync<string[]>(BoxAndTheme);

        Assert.Equal("\"An error has occurred.\"", found[0]);
        Assert.Equal([found[3], found[4]], found[1..3]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PlainErrorBoundary_ShouldShowTheAppsText_WhenTheAppSetsTheToken(string browser)
    {
        var page = await OpenAsync(browser, "/error-boundary");
        var box = page.GetByTestId("worded").Locator(".blazor-error-boundary");

        var text = await box.EvaluateAsync<string>("box => getComputedStyle(box, '::after').content");

        Assert.Equal("\"Ein Fehler ist aufgetreten.\"", text);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TbErrorBoundary_ShouldShowItsMessageAndTheContentAgain_WhenRetryIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/error-boundary");
        var boundary = page.Tb().ErrorBoundary();
        Assert.Equal("Something went wrong.", await boundary.MessageAsync());
        await Expect(boundary.Element).ToHaveAttributeAsync("role", "alert");

        await boundary.RetryAsync();

        await Expect(page.GetByText("Pine Hollow loop is dry.")).ToBeVisibleAsync();
        await Expect(boundary.Element).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldRetryOnceInteractive_WhenThePageIsStillPrerendered(string browser)
    {
        var (page, held) = await OpenHeldAsync(browser, "/error-boundary");

        var retrying = page.Tb().ErrorBoundary().RetryAsync();
        await page.WaitForTimeoutAsync(300);
        held.SetResult();
        await retrying;

        await Expect(page.GetByText("Pine Hollow loop is dry.")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TbErrorBoundary_ShouldShowItsMessageWithoutRetry_WhenThePageIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-error-boundary");
        var boundary = page.Tb().ErrorBoundary();

        Assert.Equal("Something went wrong.", await boundary.MessageAsync());
        await Expect(boundary.Element.Locator("[data-part=retry]")).ToHaveCountAsync(0);
        var retry = await Assert.ThrowsAsync<InvalidOperationException>(boundary.RetryAsync);
        Assert.Contains("static page", retry.Message);
    }
}
