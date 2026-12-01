using System.Diagnostics;

namespace Trailblazor.BrowserTests;

// A class of its own, since SlowLinkGridScrollTests reruns GridScrollTests with a delay and would time the delay,
// not the scroll.
public class GridManyRowsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const int Steps = 50;

    // The scroll took 1.7 to 3.2 seconds locally, and 16.5 when each step drew 2,000 rows; CONTRIBUTING has the rest.
    private static readonly TimeSpan ScrollLimit = TimeSpan.FromSeconds(15);

    // How many rows the table holds once a drawn row sits across the middle of the box, or 0 until then.
    private const string RowsOnceDrawn = """
        box => {
            const view = box.getBoundingClientRect();
            const middle = (view.top + view.bottom) / 2;
            const drawn = [...box.querySelectorAll("tbody tr[data-part=row]")].some(row => {
                const place = row.getBoundingClientRect();
                return place.top <= middle && place.bottom >= middle;
            });
            return drawn ? box.querySelectorAll("tr").length : 0;
        }
        """;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task VirtualRows_ShouldScrollToTheLastOfAHundredThousandRowsInTime_WhenScrolledInSteps(string browser)
    {
        var page = await OpenAsync(browser, "/examples/data-grid/many-rows");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show 100,000 entries" }).ClickAsync();
        var table = page.GetByRole(AriaRole.Table, new() { Name = "Trail log", Exact = true });
        await Expect(table.Locator("tbody tr[data-part=row]").First).ToBeVisibleAsync();
        var box = await page.Locator("[data-part=scroll]").Filter(new() { Has = table }).ElementHandleAsync();
        var mostRows = 0;

        var scrolled = Stopwatch.StartNew();
        for (var step = 1; step <= Steps; step++)
        {
            await box.EvaluateAsync("(box, part) => box.scrollTop = (box.scrollHeight - box.clientHeight) * part",
                (double)step / Steps);
            var rows = await (await page.WaitForFunctionAsync(RowsOnceDrawn, box)).JsonValueAsync<int>();
            mostRows = Math.Max(mostRows, rows);
        }

        await Expect(table.Locator("tr[data-key='100000']")).ToBeInViewportAsync();
        scrolled.Stop();
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"{browser}: the scroll took {scrolled.Elapsed.TotalSeconds:N1} seconds, with at most {mostRows} rows.");
        Assert.True(mostRows <= 100, $"The table held {mostRows} rows at once, more than 100.");
        Assert.True(scrolled.Elapsed < ScrollLimit, $"The scroll took {scrolled.Elapsed.TotalSeconds:N1} seconds, "
            + $"over the {ScrollLimit.TotalSeconds:N0}-second limit.");
    }
}
