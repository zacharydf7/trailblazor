namespace Trailblazor.BrowserTests;

// The timeline's scripts that know nothing of the scheduler, so the Gantt chart can use them too.
public class TimelineScriptTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Page = "/examples/scheduler/timeline";

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SlotAlong_ShouldCountSlotsFromTheStartOfEitherAxis_WhenGivenAPoint(string browser)
    {
        var page = await OpenAsync(browser, Page);

        var slots = await page.EvaluateAsync<int[]>("""
            async () => {
                const { slotAlong } = await import('/_content/Trailblazor/bar-drag.js');
                const point = { clientX: 250, clientY: 130 };
                return [slotAlong(point, 100, 48, 'horizontal'), slotAlong(point, 400, -48, 'horizontal'),
                    slotAlong(point, 10, 40), slotAlong(point, 300, 48, 'horizontal')];
            }
            """);

        // Right to left, slots count from the start edge on the right, so their size is negative.
        Assert.Equal([3, 3, 3, -2], slots);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task InView_ShouldGiveTheRowsAndColumnsUnderTheHeaders_WhenTheBoxIsScrolled(string browser)
    {
        var page = await OpenAsync(browser, Page);

        var view = await page.EvaluateAsync<int[]>("""
            async () => {
                const { inView } = await import('/_content/Trailblazor/scroll-window.js');
                const scroller = document.createElement('div');
                scroller.style.cssText = 'inline-size: 300px; block-size: 200px; overflow: hidden';
                scroller.innerHTML = '<div style="inline-size: 3100px; block-size: 5030px"></div>';
                document.body.append(scroller);
                scroller.scrollTop = 500;
                scroller.scrollLeft = 240;
                const { rows, columns } = inView(scroller, { rowSize: 50, columnSize: 40, rowStart: 30,
                    columnStart: 100, rows: 100, columns: 75 });
                scroller.scrollTop = 99999;
                const end = inView(scroller, { rowSize: 50, columnSize: 40, rowStart: 30, columnStart: 100, rows: 100,
                    columns: 75 });
                scroller.remove();
                return [...rows, ...columns, ...end.rows];
            }
            """);

        Assert.Equal([10, 13, 6, 10, 96, 99], view);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task WatchScrollWindow_ShouldReportTheViewOnlyOnceItLeavesTheDrawnRows_WhenTheBoxScrolls(
        string browser)
    {
        var page = await OpenAsync(browser, Page);

        var reports = await page.EvaluateAsync<string[]>("""
            async () => {
                const { watchScrollWindow } = await import('/_content/Trailblazor/scroll-window.js');
                const scroller = document.createElement('div');
                scroller.style.cssText = 'inline-size: 300px; block-size: 200px; overflow: hidden';
                scroller.innerHTML = '<div style="inline-size: 300px; block-size: 5000px"></div>';
                document.body.append(scroller);
                const reports = [];
                const frame = () => new Promise(resolve => requestAnimationFrame(resolve));
                const settle = async () => {
                    await frame();
                    await frame();
                    await new Promise(resolve => setTimeout(resolve, 20));
                };
                // As the server would, the rows drawn follow each report with three more either side.
                let drawn = [0, 9];
                const watcher = watchScrollWindow(scroller, {
                    measure: () => ({ rowSize: 50, columnSize: 300, rowStart: 0, columnStart: 0, rows: 100,
                        columns: 1 }),
                    drawn: () => ({ rows: drawn, columns: [0, 0] }),
                    onChange: view => {
                        reports.push(view.rows.join('-'));
                        drawn = [view.rows[0] - 3, view.rows[1] + 3];
                    },
                });
                scroller.scrollTop = 150;
                await settle();
                const inside = reports.length;
                scroller.scrollTop = 1000;
                await settle();
                scroller.scrollTop = 1040;
                await settle();
                watcher.dispose();
                scroller.remove();
                return [String(inside), ...reports];
            }
            """);

        Assert.Equal(["0", "20-23"], reports);
    }
}
