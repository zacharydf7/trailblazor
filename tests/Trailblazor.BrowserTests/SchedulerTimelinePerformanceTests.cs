using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// Scrolling a month's timeline of a thousand resources and twenty thousand events, on Blazor Server over a slow link
// and on WebAssembly. Only Chromium reports long tasks, those that keep the page from answering for over 50 ms.
public class SchedulerTimelinePerformanceTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // The longest task took 25 to 41 ms locally and up to 121 ms on CI, and 470 ms when every column was drawn.
    private const double LongTaskLimit = 200;

    [Theory, InlineData("server"), InlineData("webassembly")]
    public async Task Scroll_ShouldRunNoTaskOver200Milliseconds_WhenAThousandResourcesScroll(string mode)
    {
        var page = await OpenAsync("chromium", $"/scheduler-timeline?mode={mode}");
        if (mode == "server")
        {
            await page.UseSlowLinkAsync(TimeSpan.FromMilliseconds(100));
            await page.ReloadAsync();
        }

        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1, new() { Timeout = 30_000 });
        await page.EvaluateAsync("""
            () => {
                window.tbLongTasks = [];
                const observer = new PerformanceObserver(list =>
                    window.tbLongTasks.push(...list.getEntries().map(task => task.duration)));
                observer.observe({ type: 'longtask' });
            }
            """);
        var scroller = page.Locator("[data-part=scroll]");

        // A quick scroll down and across, a step every 100 ms, as a wheel or a dragged scroll bar moves.
        for (var step = 0; step < 40; step++)
        {
            await scroller.EvaluateAsync("scroller => { scroller.scrollTop += 600; scroller.scrollLeft += 400; }");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        // Then the rows in view are drawn.
        await page.WaitForFunctionAsync("""
            () => {
                const grid = document.querySelector('[role=grid]');
                const row = grid.querySelector('[role=row][data-resource]');
                const top = Math.floor(grid.parentElement.scrollTop / row.getBoundingClientRect().height);
                const [first, last] = grid.dataset.rowWindow.split(',').map(Number);
                return top >= first && top <= last && grid.querySelector(`[role=row][data-resource="${top}"]`);
            }
            """, null, new() { Timeout = 30_000 });
        var tasks = await page.EvaluateAsync<double[]>("() => window.tbLongTasks");

        var said = $"{mode}: {tasks.Length} long tasks ({string.Join(", ", tasks.Select(task => $"{task:0} ms"))})";
        TestContext.Current.TestOutputHelper?.WriteLine(said);
        Assert.True(tasks.All(task => task <= LongTaskLimit), said);
    }
}
