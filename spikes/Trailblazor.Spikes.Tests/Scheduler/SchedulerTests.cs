using System.Text.Json;

namespace Trailblazor.Spikes.Tests.Scheduler;

// The scheduler spike (#828). See spikes/scheduler/README.md.
public class SchedulerTests(SpikeFixture fixture) : SpikeTest(fixture)
{
    public static TheoryData<string> ModesOnly => new(BrowsersAndModes.Modes);

    // Criterion 1. Timing criteria are explicit measurements: run them with --explicit only.
    [Theory(Explicit = true), MemberData(nameof(ModesOnly))]
    public async Task Week_ShouldRenderFiveHundredEventsWithin300Milliseconds_WhenShown(string mode)
    {
        await using var proxy = new LatencyProxy(Fixture.BaseAddress, TimeSpan.FromMilliseconds(50));
        var page = await OpenThrottledAsync(mode, "/scheduler?events=500", proxy);

        var shown = await page.EvaluateAsync<double>("() => window.schedulerSpike.measureShow(500)");
        var nodes = await page.EvaluateAsync<int>("() => window.schedulerSpike.domNodes()");

        RecordMeasurement($"Week of 500 events ({mode}): shown in {shown:F0} ms, {nodes} DOM nodes");
        Assert.InRange(shown, 0, 300);
        Assert.Empty(ScriptErrors);
    }

    // Criterion 2.
    [Theory(Explicit = true), MemberData(nameof(ModesOnly))]
    public async Task Week_ShouldHaveNoLongTaskOver50Milliseconds_WhenDraggingAnEvent(string mode)
    {
        await using var proxy = new LatencyProxy(Fixture.BaseAddress, TimeSpan.FromMilliseconds(50));
        var page = await OpenThrottledAsync(mode, "/scheduler?events=500", proxy);
        await page.EvaluateAsync("() => window.schedulerSpike.measureShow(500)");

        await page.EvaluateAsync("() => window.schedulerSpike.startLongTasks()");
        await DragAsync(page, eventId: 0, day: 3, slot: 20);
        await page.WaitForFunctionAsync("() => window.schedulerSpike.lastDrop() !== null");
        var drag = await page.EvaluateAsync<JsonElement>("() => window.schedulerSpike.stopLongTasks()");
        var drop = await page.EvaluateAsync<double>("() => window.schedulerSpike.lastDrop()");

        RecordMeasurement($"Week drag ({mode}): {drag}, drop painted in {drop:F0} ms");
        Assert.InRange(drag.GetProperty("longest").GetDouble(), 0, 50);
        Assert.Empty(ScriptErrors);
    }

    // Criterion 3.
    [Theory(Explicit = true), MemberData(nameof(ModesOnly))]
    public async Task Timeline_ShouldScrollWithoutLongTasksOver50Milliseconds_WhenShowingAThousandResources(string mode)
    {
        await using var proxy = new LatencyProxy(Fixture.BaseAddress, TimeSpan.FromMilliseconds(50));
        var page = await OpenThrottledAsync(mode, "/scheduler?view=timeline&resources=1000&events=20000", proxy);
        var shown = await page.EvaluateAsync<double>("() => window.schedulerSpike.measureShow(1)");
        await page.WaitForTimeoutAsync(500);
        var nodes = await page.EvaluateAsync<int>("() => window.schedulerSpike.domNodes()");

        var scroll = await page.EvaluateAsync<JsonElement>("() => window.schedulerSpike.measureScroll(80, 400)");

        RecordMeasurement($"Timeline of 1,000 resources and 20,000 events ({mode}): shown in {shown:F0} ms, " +
            $"{nodes} DOM nodes, scroll {scroll}");
        Assert.InRange(scroll.GetProperty("longestTask").GetDouble(), 0, 50);
        Assert.Empty(ScriptErrors);
    }

    [Theory, ClassData(typeof(BrowsersAndModes))]
    public async Task Events_ShouldEachSitInsideTheCellWhereTheyStart_WhenTheWeekIsShown(string browser, string mode)
    {
        var page = await OpenAsync(browser, mode, "/scheduler?events=500");
        await Expect(page.GetByTestId("attached")).ToHaveTextAsync("True");
        await page.EvaluateAsync("() => window.schedulerSpike.measureShow(500)");

        var misplaced = await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.sched-event')].filter(event => {
                const cell = event.parentElement;
                const top = event.getBoundingClientRect().top;
                const box = cell.getBoundingClientRect();
                return cell.getAttribute('role') !== 'gridcell' || top < box.top - 1 || top >= box.bottom;
            }).map(event => event.dataset.event)
            """);

        Assert.Empty(misplaced);
        Assert.Equal(500, await page.GetByRole(AriaRole.Grid).GetByRole(AriaRole.Button).CountAsync());
        Assert.Empty(ScriptErrors);
    }

    [Theory, MemberData(nameof(ModesOnly))]
    public async Task Drag_ShouldMoveTheEventIntoTheCellItWasDroppedOn_WhenReleased(string mode)
    {
        var page = await OpenAsync("chromium", mode, "/scheduler?events=500");
        await Expect(page.GetByTestId("attached")).ToHaveTextAsync("True");
        await page.EvaluateAsync("() => window.schedulerSpike.measureShow(500)");

        await DragAsync(page, eventId: 0, day: 3, slot: 20);

        await Expect(page.Locator(".sched-cell[data-day='3'][data-slot='20'] [data-event='0']")).ToBeAttachedAsync();
        Assert.Empty(ScriptErrors);
    }

    private async Task<IPage> OpenThrottledAsync(string mode, string path, LatencyProxy proxy)
    {
        var page = await OpenAsync("chromium", mode, path, mode == "server" ? proxy.Address : null);
        await Expect(page.GetByTestId("attached")).ToHaveTextAsync("True");
        var session = await page.Context.NewCDPSessionAsync(page);
        await session.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 4 });
        return page;
    }

    // Presses on the event, moves in steps to the target cell's top left quarter, and releases.
    private static async Task DragAsync(IPage page, int eventId, int day, int slot)
    {
        var source = page.Locator($".sched-event[data-event='{eventId}']");
        var target = page.Locator($".sched-cell[data-day='{day}'][data-slot='{slot}']");
        await target.ScrollIntoViewIfNeededAsync();
        await source.ScrollIntoViewIfNeededAsync();
        var from = (await source.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X + 4, from.Y + 4);
        await page.Mouse.DownAsync();
        var to = (await target.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(to.X + to.Width / 4, to.Y + to.Height / 4, new() { Steps = 20 });
        await page.Mouse.UpAsync();
    }
}
