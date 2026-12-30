using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Loads that throw, on a page that has to keep working afterward.
public class FailedLoadTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scheduler_ShouldLeaveThePageAnsweringAndLoadOnRetry_WhenTheNextWeekFailsToLoad(string browser)
    {
        var page = await OpenAsync(browser, "/failed-loads");
        var scheduler = page.GetByRole(AriaRole.Group, new() { Name = "Bookings", Exact = true });
        await Expect(scheduler.Locator("[data-part=event]")).ToHaveCountAsync(1);
        await page.GetByLabel("Service on").UncheckAsync();

        await scheduler.Locator("[data-part=next]").ClickAsync();

        await Expect(scheduler.Locator("[data-part=failed]")).ToContainTextAsync("Couldn't load the events.");
        await AssertAnswersAsync(page);

        await RetryAsync(page, scheduler);
        await Expect(scheduler.Locator("[data-text='Booking June 21']")).ToBeVisibleAsync();
        await Expect(scheduler).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task VirtualList_ShouldLeaveThePageAnsweringAndLoadOnRetry_WhenItsItemsFailToLoad(string browser) =>
        ScrollPastAFailureAsync(browser, "Readings", "Reading");

    [Theory, ClassData(typeof(AllBrowsers))]
    public Task VirtualList_ShouldLeaveThePageAnsweringAndLoadOnRetry_WhenAPageFailsToLoad(string browser) =>
        ScrollPastAFailureAsync(browser, "Log", "Entry");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualList_ShouldShowTheFailureWithoutWaiting_WhenItOpensAtAnItem(string browser)
    {
        var page = await OpenAsync(browser, "/failed-loads");

        // Well inside the 5 seconds the list would otherwise stay hidden, waiting for a count.
        await Expect(page.Locator("[data-part=feed][aria-label='Archive']").GetByText("Couldn't load the items."))
            .ToBeVisibleAsync(new() { Timeout = 2_500 });
    }

    private async Task ScrollPastAFailureAsync(string browser, string list, string item)
    {
        var page = await OpenAsync(browser, "/failed-loads");
        var found = page.Locator($"[data-part=feed][aria-label='{list}']");
        await Expect(found.GetByText($"{item} 1", new() { Exact = true })).ToBeVisibleAsync();
        await page.GetByLabel("Service on").UncheckAsync();

        await found.EvaluateAsync("list => { list.scrollIntoView(); list.scrollTop = list.scrollHeight; }");

        var failed = found.Locator("[data-part=failed]");
        await Expect(failed).ToContainTextAsync("Couldn't load the items.");
        await Expect(failed).ToBeInViewportAsync(new() { Ratio = 1 });
        await AssertAnswersAsync(page);

        await RetryAsync(page, found);
        await Expect(found.Locator("[data-part=placeholder]")).ToHaveCountAsync(0);
        var middle = await found.EvaluateAsync<string>("""
            list => {
                const box = list.getBoundingClientRect();
                const inside = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
                return inside.closest('[data-part]').getAttribute('aria-label');
            }
            """);
        Assert.StartsWith(item, middle);
        await Expect(found).ToBeFocusedAsync();
        await Expect(found).ToHaveRoleAsync(AriaRole.Feed);
    }

    private static async Task AssertAnswersAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Count" }).ClickAsync();
        await Expect(page.GetByTestId("presses")).ToHaveTextAsync("1");
    }

    private static async Task RetryAsync(IPage page, ILocator failing)
    {
        await page.GetByLabel("Service on").CheckAsync();
        await failing.GetByRole(AriaRole.Button, new() { Name = "Retry" }).ClickAsync();
        await Expect(failing.Locator("[data-part=failed]")).ToHaveCountAsync(0);
    }
}
