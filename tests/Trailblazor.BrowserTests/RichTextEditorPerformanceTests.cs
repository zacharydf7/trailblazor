using System.Globalization;
using Trailblazor.Testing.Playwright;
using static Trailblazor.BrowserTests.RichTextEditorTests;

namespace Trailblazor.BrowserTests;

// Pages that other tests open at the same time slow these timings, so this class runs with no other test.
[CollectionDefinition(nameof(EditorTimings), DisableParallelization = true)]
public sealed class EditorTimings;

// Times the rich text editor on long documents: from a key press in the middle of the document to the paint after it,
// and from leaving the editor until the app has the value. On a server, the page runs over a slow link.
[Collection(nameof(EditorTimings))]
public class RichTextEditorPerformanceTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const int Samples = 9;
    // A key press at 200 pages may take up to this many times as long as at 10, counting at least a frame at 10, since
    // a key press shows in a frame at best. Before #868, Enter took 8 to 10 times as long at 200 pages.
    private const double MostGrowth = 3;
    private const double Frame = 1000.0 / 60;
    // Far above any median on a fast machine, so a slower CI runner stays under it.
    private const double MostKeyTime = 150;
    // About three times a fast machine's medians. Before #868, a WebAssembly send took up to 7 s at 200 pages.
    private static readonly Dictionary<int, double> MostSendTime = new() { [10] = 600, [200] = 1_500 };

    // Each key press notes the time from its keydown to the paint after it: a frame's callbacks run before its paint,
    // and a task queued from one runs after it.
    private const string TimeEachKey = """
        () => {
            window.keyTimes = [];
            addEventListener('keydown', () => {
                const pressed = performance.now();
                requestAnimationFrame(() => setTimeout(() => window.keyTimes.push(performance.now() - pressed)));
            }, true);
        }
        """;

    // Leaves the editor, which sends its value, and times it until the app has answered every send.
    private const string TimeTheSend = """
        editor => new Promise(resolve => {
            const left = performance.now();
            const answered = new MutationObserver(() => {
                if (editor.dataset.sendsAnswered !== editor.dataset.sends) return;
                answered.disconnect();
                resolve(performance.now() - left);
            });
            answered.observe(editor, { attributes: true, attributeFilter: ['data-sends-answered'] });
            editor.blur();
        })
        """;

    // A plain paragraph near the middle of the document, scrolled into view.
    private const string MiddleParagraph = """
        editor => {
            const blocks = [...editor.querySelectorAll('p, h1, h2, h3, li, hr, img, td, th')];
            let block = Math.floor(blocks.length / 2);
            while (blocks[block].localName !== 'p') block++;
            blocks[block].scrollIntoView({ block: 'center' });
            return block;
        }
        """;

    public static TheoryData<string, string> Cases()
    {
        var cases = new TheoryData<string, string>();
        foreach (var browser in AllBrowsers.Names)
        {
            cases.Add(browser, "server");
            cases.Add(browser, "webassembly");
        }

        return cases;
    }

    protected override Task PreparePageAsync(IPage page) => page.UseSlowLinkAsync(SlowLinkDelay.Value);

    [Theory, MemberData(nameof(Cases))]
    public async Task Editor_ShouldStayWithinItsTimeBudgets_WhenTheDocumentIsLong(string browser, string mode)
    {
        Assert.SkipWhen(Popped, ScrollsThePage);
        var timings = new Dictionary<int, Timing>();
        foreach (var pages in new[] { 10, 50, 200 })
        {
            timings[pages] = await TimeAsync(browser, mode, pages, timesSends: MostSendTime.ContainsKey(pages));
        }

        var (small, large) = (timings[10], timings[200]);
        Assert.True(large.Typing < MostGrowth * Math.Max(small.Typing, Frame)
            && large.Enter < MostGrowth * Math.Max(small.Enter, Frame), string.Create(CultureInfo.InvariantCulture,
            $"Typing took {small.Typing:N1} ms at 10 pages and {large.Typing:N1} ms at 200, and Enter {small.Enter:N1} "
            + $"and {large.Enter:N1} ms."));
        Assert.All(timings, timing => Assert.True(timing.Value.Typing < MostKeyTime && timing.Value.Enter < MostKeyTime,
            string.Create(CultureInfo.InvariantCulture, $"At {timing.Key} pages, typing took {timing.Value.Typing:N1} "
                + $"ms and Enter {timing.Value.Enter:N1} ms.")));
        Assert.All(MostSendTime, most => Assert.True(timings[most.Key].Send < most.Value, string.Create(
            CultureInfo.InvariantCulture, $"At {most.Key} pages, the send took {timings[most.Key].Send:N0} ms.")));
    }

    private sealed record Timing(double Typing, double Enter, double Send);

    private async Task<Timing> TimeAsync(string browser, string mode, int pages, bool timesSends)
    {
        var page = await OpenAsync(browser, $"/rich-text-long?mode={mode}&pages={pages}");
        var editor = Editor(page, "Contract");
        await Expect(editor).ToHaveAttributeAsync("data-ready", "", new() { Timeout = 60_000 });
        await page.EvaluateAsync(TimeEachKey);

        var sends = new List<double>();
        var typing = await TimeKeysAsync(page, editor, "e");
        if (timesSends)
        {
            sends.Add(await editor.EvaluateAsync<double>(TimeTheSend));
        }

        var enter = await TimeKeysAsync(page, editor, "Enter");
        if (timesSends)
        {
            sends.Add(await editor.EvaluateAsync<double>(TimeTheSend));
            await TimeKeysAsync(page, editor, "s", samples: 0);
            sends.Add(await editor.EvaluateAsync<double>(TimeTheSend));
        }

        var length = await page.GetByTestId("length").TextContentAsync();
        var timing = new Timing(Median(typing), Median(enter), timesSends ? Median(sends) : double.NaN);
        var sent = timesSends
            ? string.Create(CultureInfo.InvariantCulture, $", send {timing.Send:N0} ms (most {sends.Max():N0})") : "";
        TestContext.Current.TestOutputHelper?.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{browser} {mode} {pages} pages, {length} characters: typing {timing.Typing:N1} ms "
            + $"(most {typing.Max():N1}), Enter {timing.Enter:N1} ms (most {enter.Max():N1}){sent}"));
        await page.Context.CloseAsync();
        return timing;
    }

    // Puts the caret in a paragraph near the middle, presses the key once to settle, then times each press after.
    private static async Task<double[]> TimeKeysAsync(IPage page, ILocator editor, string key, int samples = Samples)
    {
        var block = await editor.EvaluateAsync<int>(MiddleParagraph);
        await CaretAsync(editor, block, 40);
        var times = new double[samples];
        for (var press = -1; press < samples; press++)
        {
            await page.EvaluateAsync("() => window.keyTimes = []");
            await page.Keyboard.PressAsync(key);
            var time = await (await page.WaitForFunctionAsync("() => window.keyTimes[0]")).JsonValueAsync<double>();
            if (press >= 0)
            {
                times[press] = time;
            }
        }

        return times;
    }

    private static double Median(IEnumerable<double> times)
    {
        var sorted = times.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
