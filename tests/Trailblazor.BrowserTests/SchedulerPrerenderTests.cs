using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SchedulerPrerenderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scheduler_ShouldKeepItsPrerenderedEventsAndLoadOnce_WhenItHasAPrerenderKey(string browser)
    {
        var (page, held) = await OpenPrerenderedAsync(browser, "persist=1");

        held.SetResult();

        // The one load is the prerendered one.
        Assert.Equal("1", await CallsAsync(page, counted: 1));
        await Expect(Talk(page, 9)).ToBeVisibleAsync();

        // Another day loads as usual.
        await page.Tb().Scheduler("Talks").GoToAsync(new(2026, 6, 10));
        await Expect(Talk(page, 10)).ToBeVisibleAsync();
        Assert.Equal("2", await CallsAsync(page, counted: 2));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scheduler_ShouldShowItsPrerenderedEventsWithoutLoading_WhenThePageTurnsInteractiveInWebAssembly(
        string browser)
    {
        var (page, held) = await OpenPrerenderedAsync(browser, "persist=1&mode=webassembly");

        held.SetResult();

        // The events crossed from the server in the page, so the provider in the browser was never called.
        Assert.Equal("0", await CallsAsync(page, counted: 1));
        await Expect(Talk(page, 9)).ToBeVisibleAsync();
    }

    private static ILocator Talk(IPage page, int day) => page.Locator($"[data-part=event][data-text='Talk on day {day}']");

    private Task<(IPage Page, TaskCompletionSource Held)> OpenPrerenderedAsync(string browser, string query) =>
        OpenPrerenderedAsync(browser, "/scheduler-prerender", query, page => Talk(page, 9));
}
