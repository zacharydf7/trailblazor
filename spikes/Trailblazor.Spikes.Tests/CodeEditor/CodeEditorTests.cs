using System.Text.Json;

namespace Trailblazor.Spikes.Tests.CodeEditor;

// Spike F. See spikes/code-editor/README.md. Every test runs on Interactive Server, where the value's transport matters.
public class CodeEditorTests(SpikeFixture fixture) : SpikeTest(fixture)
{
    private const string Input = "[data-part=input]";

    private int _serverErrorsBefore;

    public static TheoryData<string> Browsers => new(BrowsersAndModes.Browsers);

    public static TheoryData<string, bool> BrowsersAndWrap
    {
        get
        {
            var data = new TheoryData<string, bool>();
            foreach (var browser in BrowsersAndModes.Browsers)
            {
                data.Add(browser, false);
                data.Add(browser, true);
            }

            return data;
        }
    }

    // Criterion 1.
    [Theory, MemberData(nameof(Browsers))]
    public async Task Typing_ShouldShowInTheMirrorWithItsTokens_WhenTypedAtTheStartMiddleAndEndOfLines(string browser)
    {
        var page = await OpenEditorAsync(browser, "?language=sql&lines=3");

        await CaretAsync(page, 0);
        await page.Keyboard.TypeAsync("-- top\n");
        var last = (await LinesAsync(page))[^1];
        await CaretAsync(page, await LengthAsync(page) - last.Length / 2);
        await page.Keyboard.TypeAsync("mid");
        await CaretAsync(page, await LengthAsync(page));
        await page.Keyboard.TypeAsync("\nselect 1;");

        Assert.Equal(await LinesAsync(page), await MirrorLinesAsync(page));
        Assert.Equal("ce-comment", await TokenAsync(page, 0, "-- top"));
        Assert.Equal("ce-keyword", await TokenAsync(page, 4, "select"));
        AssertNoErrors();
    }

    // Criterion 1: a block comment colors the lines after it until it closes.
    [Theory, MemberData(nameof(Browsers))]
    public async Task Typing_ShouldCarryABlockCommentOverTheLinesAfter_WhenOneOpensAndCloses(string browser)
    {
        var page = await OpenEditorAsync(browser, "?language=sql&lines=6");
        var lines = await LinesAsync(page);

        await CaretAsync(page, lines[0].Length + 1 + lines[1].Length + 1 + lines[2].Length);
        await page.Keyboard.TypeAsync(" /* note");
        await WaitForFramesAsync(page);
        Assert.Equal("ce-comment", await TokenAsync(page, 3, "update"));
        Assert.Equal("ce-comment", await TokenAsync(page, 5, "update"));
        await page.Keyboard.TypeAsync(" */");
        await WaitForFramesAsync(page);

        Assert.Equal("ce-keyword", await TokenAsync(page, 3, "update"));
        Assert.Equal("ce-keyword", await TokenAsync(page, 5, "update"));
        Assert.Equal(await LinesAsync(page), await MirrorLinesAsync(page));
        AssertNoErrors();
    }

    // Criterion 1: an edit near the top before idle tokenizing reaches the end, then a look at the last lines.
    [Theory, MemberData(nameof(Browsers))]
    public async Task Typing_ShouldColorTheLastLines_WhenAnEditCameBeforeTokenizingReachedThem(string browser)
    {
        // Idle tokenizing never runs, so only the lines drawn so far are tokenized.
        var page = await OpenEditorAsync(browser, "?language=sql&lines=2000", page => page.AddInitScriptAsync(
            "window.requestIdleCallback = () => 0; window.cancelIdleCallback = () => {};"));

        await CaretAsync(page, 0);
        await page.Keyboard.TypeAsync("-- top\n");
        await page.Locator(Input).EvaluateAsync("input => input.scrollTop = input.scrollHeight");
        await WaitForFramesAsync(page);

        var drawn = await page.Locator("[data-part=mirror]").EvaluateAsync<int>("mirror => mirror.children.length");
        Assert.Equal("ce-keyword", await TokenAsync(page, drawn - 1, "update"));
        AssertNoErrors();
    }

    // Criterion 2.
    [Fact]
    public async Task Composition_ShouldCommitTheTextAndMirrorIt_WhenAnInputMethodComposes()
    {
        var page = await OpenEditorAsync("chromium", "?language=sql&lines=2");
        await CaretAsync(page, 7);
        var session = await page.Context.NewCDPSessionAsync(page);

        await session.SendAsync("Input.imeSetComposition",
            new() { ["text"] = "に", ["selectionStart"] = 1, ["selectionEnd"] = 1 });
        await session.SendAsync("Input.imeSetComposition",
            new() { ["text"] = "にほ", ["selectionStart"] = 2, ["selectionEnd"] = 2 });
        await WaitForFramesAsync(page);
        Assert.Equal(await LinesAsync(page), await MirrorLinesAsync(page));
        await session.SendAsync("Input.insertText", new() { ["text"] = "日本" });
        await WaitForFramesAsync(page);

        var lines = await LinesAsync(page);
        Assert.StartsWith("/* Segm日本ents", lines[0]);
        Assert.Equal(lines, await MirrorLinesAsync(page));
        AssertNoErrors();
    }

    // Criterion 3, at 100%, 125%, 150% and 200% CSS zoom, which stands in for the browser's zoom.
    [Theory, MemberData(nameof(BrowsersAndWrap))]
    public async Task Alignment_ShouldPutTheMirrorUnderTheTextareasText_WhenZoomed(string browser, bool wrap)
    {
        var page = await OpenEditorAsync(browser, $"?language=sql&lines=40{(wrap ? "&wrap=on" : "")}");

        foreach (var zoom in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            await page.EvaluateAsync("zoom => document.documentElement.style.zoom = String(zoom)", zoom);
            await WaitForFramesAsync(page);
            await AssertAlignedAsync(page, $"{browser} wrap {wrap} zoom {zoom}");
        }

        AssertNoErrors();
    }

    // Criterion 3, with a proportional web font held back until the editor has measured and drawn in the fallback
    // font. Screenshots wait for web fonts, so the alignment is checked once the font arrives.
    [Theory, MemberData(nameof(BrowsersAndWrap))]
    public async Task Alignment_ShouldPutTheMirrorUnderTheTextareasText_WhenTheFontArrivesLate(string browser, bool wrap)
    {
        const string Loaded = "() => [...document.fonts].some(face => face.family === 'SpikeLate' && face.status === 'loaded')";
        var font = new TaskCompletionSource();
        var page = await OpenEditorAsync(browser, $"?language=sql&lines=40&font=late{(wrap ? "&wrap=on" : "")}",
            async page => await page.RouteAsync("**/fonts/late.woff2", async route =>
            {
                await font.Task;
                await route.ContinueAsync();
            }), waitUntil: WaitUntilState.DOMContentLoaded);
        Assert.False(await page.EvaluateAsync<bool>(Loaded));

        font.SetResult();

        await page.WaitForFunctionAsync(Loaded);
        await WaitForFramesAsync(page);

        await AssertAlignedAsync(page, $"{browser} wrap {wrap} after the font");
        AssertNoErrors();
    }

    // Criterion 3, at a device pixel ratio of 1.25, as a 125% display scale gives, where pixels fall between glyphs.
    [Theory, MemberData(nameof(BrowsersAndWrap))]
    public async Task Alignment_ShouldPutTheMirrorUnderTheTextareasText_WhenThePixelRatioIsFractional(string browser,
        bool wrap)
    {
        var page = await OpenEditorAsync(browser, $"?language=sql&lines=40{(wrap ? "&wrap=on" : "")}",
            options: new() { DeviceScaleFactor = 1.25f });

        await AssertAlignedAsync(page, $"{browser} wrap {wrap} pixel ratio 1.25");
        AssertNoErrors();
    }

    // Criterion 3, as a scrollbar appears and as the textarea scrolls.
    [Theory, MemberData(nameof(BrowsersAndWrap))]
    public async Task Alignment_ShouldPutTheMirrorUnderTheTextareasText_WhenAScrollbarAppearsAndItScrolls(
        string browser, bool wrap)
    {
        var page = await OpenEditorAsync(browser, $"?language=sql&lines=4{(wrap ? "&wrap=on" : "")}");
        Assert.False(await page.Locator(Input).EvaluateAsync<bool>("input => input.scrollHeight > input.clientHeight"));

        await CaretAsync(page, await LengthAsync(page));
        await page.Keyboard.TypeAsync(string.Concat(Enumerable.Repeat("\nselect name from segments where id = 1;", 30)));
        await WaitForFramesAsync(page);
        Assert.True(await page.Locator(Input).EvaluateAsync<bool>("input => input.scrollHeight > input.clientHeight"));
        await AssertAlignedAsync(page, $"{browser} wrap {wrap} with a scrollbar");
        await page.Locator(Input).EvaluateAsync("input => { input.scrollTop = 230; input.scrollLeft = 40; }");
        await WaitForFramesAsync(page);

        await AssertAlignedAsync(page, $"{browser} wrap {wrap} scrolled");
        AssertNoErrors();
    }

    // Criterion 4.
    [Theory, MemberData(nameof(Browsers))]
    public async Task Tab_ShouldIndentAndOutdentAndEscapeThenTabShouldLeave_WhenPressed(string browser)
    {
        var page = await OpenEditorAsync(browser, "?language=json&lines=4");
        var before = await LinesAsync(page);

        await CaretAsync(page, 0);
        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("    " + before[0], (await LinesAsync(page))[0]);
        await page.Locator(Input).EvaluateAsync("input => input.setSelectionRange(0, input.value.length)");
        await page.Keyboard.PressAsync("Tab");
        string[] indented = ["        " + before[0], .. before.Skip(1).Select(line => "    " + line)];
        Assert.Equal(indented, await LinesAsync(page));
        await page.Keyboard.PressAsync("Shift+Tab");
        string[] outdented = ["    " + before[0], .. before.Skip(1)];
        Assert.Equal(outdented, await LinesAsync(page));
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByTestId("after")).ToBeFocusedAsync();
        Assert.Equal(await LinesAsync(page), await MirrorLinesAsync(page));
        AssertNoErrors();
    }

    // Criterion 5.
    [Theory, MemberData(nameof(Browsers))]
    public async Task Undo_ShouldTakeBackAnIndentAsOneStep_WhenUndoAndRedoArePressed(string browser)
    {
        var page = await OpenEditorAsync(browser, "?language=json&lines=4");
        var before = await page.Locator(Input).InputValueAsync();
        await page.Locator(Input).EvaluateAsync("input => { input.focus(); input.setSelectionRange(0, 12); }");

        await page.Keyboard.PressAsync("Tab");
        var indented = await page.Locator(Input).InputValueAsync();
        Assert.NotEqual(before, indented);
        await page.Keyboard.PressAsync("Control+z");
        Assert.Equal(before, await page.Locator(Input).InputValueAsync());
        // WebKit's textarea redoes only with Ctrl+Shift+Z, as on macOS.
        await page.Keyboard.PressAsync(browser == "webkit" ? "Control+Shift+z" : "Control+y");
        Assert.Equal(indented, await page.Locator(Input).InputValueAsync());
        await page.Keyboard.PressAsync("Control+z");
        await page.Keyboard.PressAsync("Control+Shift+z");

        Assert.Equal(indented, await page.Locator(Input).InputValueAsync());
        Assert.Equal(await LinesAsync(page), await MirrorLinesAsync(page));
        AssertNoErrors();
    }

    // Criterion 6.
    [Theory, MemberData(nameof(Browsers))]
    public async Task ForcedColors_ShouldHideTheMirrorAndShowTheTextareasText_WhenActive(string browser)
    {
        var page = await OpenEditorAsync(browser, "?language=json&lines=4",
            options: new() { ForcedColors = ForcedColors.Active });

        await Expect(page.Locator("[data-part=mirror]")).ToBeHiddenAsync();
        var color = await page.Locator(Input).EvaluateAsync<string>("input => getComputedStyle(input).color");
        Assert.NotEqual("rgba(0, 0, 0, 0)", color);
        AssertNoErrors();
    }

    // Criterion 8.
    [Theory, MemberData(nameof(Browsers))]
    public async Task Transport_ShouldReachDotNetIntact_WhenTheValueIsOneMegabyte(string browser)
    {
        var page = await OpenEditorAsync(browser, "?language=json&lines=4");
        await page.GetByTestId("set-large").ClickAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('[data-part=input]').value.length > 900000");

        await CaretAsync(page, await LengthAsync(page));
        // Chromium commits text that no key produces the way an input method does, which is slow at this size.
        await page.Keyboard.TypeAsync("\n\"end\" ");
        await page.Locator(Input).EvaluateAsync("input => document.execCommand('insertText', false, 'é 日本 😀')");
        await page.GetByTestId("after").ClickAsync();

        var expected = await page.Locator(Input).EvaluateAsync<string>("""
            input => {
                let hash = 2166136261;
                for (let i = 0; i < input.value.length; i++) {
                    hash = Math.imul(hash ^ input.value.charCodeAt(i), 16777619) >>> 0;
                }
                return `${input.value.length} ${hash.toString(16).padStart(8, '0')}`;
            }
            """);
        await Expect(page.GetByTestId("received")).ToHaveTextAsync(expected, new() { Timeout = 15000 });
        RecordMeasurement($"code-editor transport {browser}: {expected}");
        AssertNoErrors();
    }

    // Criterion 7: per keystroke at 5,000 and 20,000 lines with wrap off, and with wrap on at growing sizes.
    [Theory(Explicit = true)]
    [InlineData("chromium", 5000, false, 1)]
    [InlineData("chromium", 5000, false, 4)]
    [InlineData("chromium", 20000, false, 1)]
    [InlineData("chromium", 20000, false, 4)]
    [InlineData("firefox", 5000, false, 1)]
    [InlineData("firefox", 20000, false, 1)]
    [InlineData("webkit", 5000, false, 1)]
    [InlineData("webkit", 20000, false, 1)]
    [InlineData("chromium", 50, true, 4)]
    [InlineData("chromium", 100, true, 4)]
    [InlineData("chromium", 200, true, 4)]
    [InlineData("chromium", 500, true, 4)]
    [InlineData("chromium", 100, true, 1)]
    [InlineData("chromium", 200, true, 1)]
    [InlineData("firefox", 200, true, 1)]
    [InlineData("webkit", 200, true, 1)]
    [InlineData("chromium", 1000, true, 4)]
    [InlineData("chromium", 2000, true, 4)]
    [InlineData("chromium", 5000, true, 4)]
    [InlineData("chromium", 1000, true, 1)]
    [InlineData("chromium", 5000, true, 1)]
    [InlineData("firefox", 1000, true, 1)]
    [InlineData("firefox", 5000, true, 1)]
    [InlineData("webkit", 1000, true, 1)]
    [InlineData("webkit", 5000, true, 1)]
    public async Task Speed_ShouldPaintEachKeystroke_WhenTheDocumentIsLong(string browser, int lines, bool wrap,
        int throttle)
    {
        var page = await OpenEditorAsync(browser, $"?language=sql&lines={lines}{(wrap ? "&wrap=on" : "")}");
        await ThrottleAsync(page, throttle);
        var middle = await page.Locator(Input).EvaluateAsync<int>(
            "input => { const lines = input.value.split('\\n'); return lines.slice(0, lines.length / 2).join('\\n').length; }");
        await CaretAsync(page, middle);
        await page.Locator(Input).EvaluateAsync("input => { input.blur(); input.focus(); }");
        await CaretAsync(page, middle);
        await page.EvaluateAsync("() => window.startCodeEditorTiming()");

        await page.Keyboard.TypeAsync(" where open = 'yes' and rating > 2 -- checked", new() { Delay = 30 });
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("select 1;", new() { Delay = 30 });
        await WaitForFramesAsync(page);

        var times = await page.EvaluateAsync<double[]>("() => window.__codeEditorTimes");
        Array.Sort(times);
        var p95 = times[(int)Math.Ceiling(times.Length * 0.95) - 1];
        RecordMeasurement($"code-editor keystroke {browser} {lines} lines wrap {(wrap ? "on" : "off")} "
            + $"throttle {throttle}x: p95 {p95:0.0} ms, median {times[times.Length / 2]:0.0} ms, max {times[^1]:0.0} ms, "
            + $"{times.Length} keys");
        await AssertMirrorShowsItsLinesAsync(page);
        AssertNoErrors();
    }

    // Criterion 7: a 1 MB value set from .NET, from the click to the paint.
    [Theory(Explicit = true)]
    [InlineData("chromium", 1)]
    [InlineData("chromium", 4)]
    [InlineData("firefox", 1)]
    [InlineData("webkit", 1)]
    public async Task Speed_ShouldRenderAValueSetFromDotNet_WhenItIsOneMegabyte(string browser, int throttle)
    {
        var page = await OpenEditorAsync(browser, "?language=json&lines=4");
        await ThrottleAsync(page, throttle);
        await page.EvaluateAsync("""
            () => {
                const button = document.querySelector('[data-testid=set-large]');
                const input = document.querySelector('[data-part=input]');
                button.addEventListener('click', () => {
                    const start = performance.now();
                    const watch = () => input.value.length > 900000
                        ? requestAnimationFrame(() => window.__setLarge = performance.now() - start)
                        : requestAnimationFrame(watch);
                    watch();
                }, { capture: true });
            }
            """);

        await page.GetByTestId("set-large").ClickAsync();
        await page.WaitForFunctionAsync("() => window.__setLarge !== undefined", null, new() { Timeout = 30000 });

        var elapsed = await page.EvaluateAsync<double>("() => window.__setLarge");
        RecordMeasurement($"code-editor set 1 MB {browser} throttle {throttle}x: {elapsed:0} ms to paint");
        AssertNoErrors();
    }

    // Criterion 7: text an input method commits, which Chromium inserts more slowly the longer the textarea is. The
    // page times from beforeinput to the next frame; the round trip also counts what Chromium does before beforeinput.
    [Theory(Explicit = true)]
    [InlineData("chromium")]
    [InlineData("firefox")]
    [InlineData("webkit")]
    public async Task Speed_ShouldCommitAnInputMethodsText_WhenTheDocumentIsLong(string browser)
    {
        foreach (var lines in new[] { 1000, 2000, 4000, 20000 })
        {
            var page = await OpenEditorAsync(browser, $"?language=sql&lines={lines}");
            var (editorPage, editorTrip) = await CommitAsync(page, Input);
            await page.EvaluateAsync(PlainTextarea, false);
            var (plainPage, plainTrip) = await CommitAsync(page, "#plain");
            RecordMeasurement($"code-editor commit {browser} {lines} lines: editor {editorPage:0} ms in the page, "
                + $"{editorTrip} ms round trip; plain textarea {plainPage:0} ms in the page, {plainTrip} ms round trip");
            await page.CloseAsync();
        }

        AssertNoErrors();
    }

    // Criterion 7's baseline: the same keys in the editor's own textarea, with its listeners, mirror and script gone.
    [Theory(Explicit = true)]
    [InlineData("chromium", 5000, false, 1)]
    [InlineData("chromium", 5000, false, 4)]
    [InlineData("chromium", 20000, false, 1)]
    [InlineData("chromium", 20000, false, 4)]
    [InlineData("chromium", 1000, true, 1)]
    [InlineData("chromium", 1000, true, 4)]
    [InlineData("firefox", 20000, false, 1)]
    [InlineData("firefox", 1000, true, 1)]
    [InlineData("webkit", 5000, false, 1)]
    [InlineData("webkit", 20000, false, 1)]
    [InlineData("webkit", 1000, true, 1)]
    public async Task Baseline_ShouldPaintEachKeystroke_WhenTheTextareaHasNoEditor(string browser, int lines, bool wrap,
        int throttle)
    {
        var page = await OpenEditorAsync(browser, $"?language=sql&lines={lines}{(wrap ? "&wrap=on" : "")}");
        Assert.True(await page.EvaluateAsync<bool>(PlainTextarea, wrap));
        var plain = page.Locator("#plain");
        await plain.EvaluateAsync("""
            input => {
                const times = [];
                input.addEventListener('keydown', () => {
                    const start = performance.now();
                    requestAnimationFrame(() => times.push(performance.now() - start));
                }, { capture: true });
                window.__codeEditorTimes = times;
            }
            """);
        await ThrottleAsync(page, throttle);
        var middle = await plain.EvaluateAsync<int>(
            "input => { const lines = input.value.split('\\n'); return lines.slice(0, lines.length / 2).join('\\n').length; }");
        await plain.EvaluateAsync("(input, at) => { input.focus(); input.setSelectionRange(at, at); }", middle);

        await page.Keyboard.TypeAsync(" where open = 'yes' and rating > 2 -- checked", new() { Delay = 30 });
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.TypeAsync("select 1;", new() { Delay = 30 });
        await WaitForFramesAsync(page);

        var times = await page.EvaluateAsync<double[]>("() => window.__codeEditorTimes");
        Array.Sort(times);
        var p95 = times[(int)Math.Ceiling(times.Length * 0.95) - 1];
        RecordMeasurement($"plain textarea keystroke {browser} {lines} lines wrap {(wrap ? "on" : "off")} "
            + $"throttle {throttle}x: p95 {p95:0.0} ms, median {times[times.Length / 2]:0.0} ms");
    }

    // Swaps the editor's textarea for a copy without its listeners, with visible text, and removes the mirror, so
    // the box, font and wrapping stay the editor's. With wrap on, it returns whether the copy wraps.
    private const string PlainTextarea = """
        wrap => {
            const input = document.querySelector('[data-part=input]');
            const plain = input.cloneNode();
            plain.value = input.value;
            plain.removeAttribute('data-part');
            plain.id = 'plain';
            plain.style.color = '#1f1f1f';
            input.replaceWith(plain);
            // Removed, not emptied: the editor's resize observer still runs once for the old textarea and draws.
            document.querySelector('[data-part=mirror]').remove();
            return !wrap || plain.scrollWidth <= plain.clientWidth;
        }
        """;

    // Commits "é" at the end of the textarea as an input method does, and returns the time from beforeinput to the next
    // frame, measured in the page, and the round trip from the test.
    private static async Task<(double InPage, long RoundTrip)> CommitAsync(IPage page, string selector)
    {
        await page.Locator(selector).EvaluateAsync("""
            input => {
                input.focus();
                input.setSelectionRange(input.value.length, input.value.length);
                window.__commit = undefined;
                input.addEventListener('beforeinput', () => {
                    const start = performance.now();
                    requestAnimationFrame(() => window.__commit = performance.now() - start);
                }, { once: true });
            }
            """);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await page.Keyboard.InsertTextAsync("é");
        await page.WaitForFunctionAsync("() => window.__commit !== undefined", null, new() { Timeout = 60000 });
        var trip = clock.ElapsedMilliseconds;
        return (await page.EvaluateAsync<double>("() => window.__commit"), trip);
    }

    private async Task<IPage> OpenEditorAsync(string browser, string query, Func<IPage, Task>? beforeNavigation = null,
        BrowserNewContextOptions? options = null, WaitUntilState? waitUntil = null)
    {
        _serverErrorsBefore = Fixture.ServerErrors.Count;
        var page = await OpenAsync(browser, "server", $"/code-editor{query}", beforeNavigation: beforeNavigation,
            options: options, waitUntil: waitUntil);
        await Expect(page.Locator("[data-testid=code-editor][data-ready]")).ToHaveCountAsync(1);
        await page.EvaluateAsync("""
            async () => {
                const module = await import('./code-editor.js');
                window.startCodeEditorTiming = () => module.startTiming(document.querySelector('[data-testid=code-editor]'));
            }
            """);
        return page;
    }

    private static async Task ThrottleAsync(IPage page, int rate)
    {
        if (rate > 1)
        {
            var session = await page.Context.NewCDPSessionAsync(page);
            await session.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = rate });
        }
    }

    private static Task CaretAsync(IPage page, int offset) => page.Locator(Input)
        .EvaluateAsync("(input, offset) => { input.focus(); input.setSelectionRange(offset, offset); }", offset);

    private static Task<int> LengthAsync(IPage page) =>
        page.Locator(Input).EvaluateAsync<int>("input => input.value.length");

    private static async Task<string[]> LinesAsync(IPage page) =>
        (await page.Locator(Input).InputValueAsync()).Split('\n');

    // Every line the mirror draws; the small documents here are drawn whole.
    private static Task<string[]> MirrorLinesAsync(IPage page) => page.Locator("[data-part=mirror]")
        .EvaluateAsync<string[]>("mirror => [...mirror.children].map(line => line.textContent.slice(0, -1))");

    // The lines the mirror draws match the textarea's lines from the first one drawn.
    private static async Task AssertMirrorShowsItsLinesAsync(IPage page)
    {
        var drawn = await page.EvaluateAsync<JsonElement>("""
            () => {
                const input = document.querySelector('[data-part=input]');
                const mirror = document.querySelector('[data-part=mirror]');
                const lines = [...mirror.children].map(line => line.textContent.slice(0, -1));
                const first = Number(document.querySelector('[data-part=gutter]').firstElementChild.textContent) - 1;
                return { first, lines };
            }
            """);
        var first = drawn.GetProperty("first").GetInt32();
        var lines = drawn.GetProperty("lines").EnumerateArray().Select(line => line.GetString()!).ToArray();
        var all = await LinesAsync(page);
        Assert.Equal(all.Skip(first).Take(lines.Length), lines);
    }

    // The class of the token that holds this text on a line of the mirror.
    private static Task<string?> TokenAsync(IPage page, int line, string text) => page.EvaluateAsync<string?>("""
        ([line, text]) => [...document.querySelector('[data-part=mirror]').children[line].children]
            .find(span => span.textContent.includes(text))?.className ?? null
        """, new object[] { line, text });

    // Screenshots the text from the mirror and from the textarea, each in one color, and finds the shift that best
    // lines them up. Aligned text lines up best with no shift at all.
    private async Task AssertAlignedAsync(IPage page, string label)
    {
        var box = page.Locator(".ce-box");
        var editor = page.GetByTestId("code-editor");
        await editor.EvaluateAsync("editor => editor.classList.add('ce-check-mirror')");
        await WaitForFramesAsync(page);
        var fromMirror = Convert.ToBase64String(await box.ScreenshotAsync());
        await editor.EvaluateAsync("editor => editor.classList.replace('ce-check-mirror', 'ce-check-input')");
        await WaitForFramesAsync(page);
        var fromInput = Convert.ToBase64String(await box.ScreenshotAsync());
        await editor.EvaluateAsync("editor => editor.classList.remove('ce-check-input')");

        var result = await page.EvaluateAsync<JsonElement>("""
            async ([a, b]) => {
                const load = async data => {
                    const image = await createImageBitmap(await (await fetch(`data:image/png;base64,${data}`)).blob());
                    const canvas = Object.assign(document.createElement('canvas'),
                        { width: image.width, height: image.height });
                    const context = canvas.getContext('2d');
                    context.drawImage(image, 0, 0);
                    return context.getImageData(0, 0, image.width, image.height);
                };
                const [first, second] = [await load(a), await load(b)];
                const width = Math.min(first.width, second.width);
                const height = Math.min(first.height, second.height);
                const ink = (image, x, y) => {
                    const at = (y * image.width + x) * 4;
                    return 255 - (image.data[at] + image.data[at + 1] + image.data[at + 2]) / 3;
                };
                let inked = 0;
                for (let y = 0; y < height; y++) {
                    for (let x = 0; x < width; x++) {
                        if (ink(first, x, y) > 96) inked++;
                    }
                }
                const shifts = [];
                for (let dy = -2; dy <= 2; dy++) {
                    for (let dx = -2; dx <= 2; dx++) {
                        let differ = 0;
                        for (let y = 2; y < height - 2; y++) {
                            for (let x = 2; x < width - 2; x++) {
                                if (Math.abs(ink(first, x, y) - ink(second, x + dx, y + dy)) > 96) differ++;
                            }
                        }
                        shifts.push({ dx, dy, differ });
                    }
                }
                shifts.sort((p, q) => p.differ - q.differ);
                const none = shifts.find(shift => shift.dx === 0 && shift.dy === 0);
                // The shift that best lines up each sixth of the box, across and down: text that drifts along a line,
                // or from line to line, needs a growing shift.
                const bandShift = (x0, x1, y0, y1) => {
                    let best = null;
                    for (let dy = -3; dy <= 3; dy++) {
                        for (let dx = -3; dx <= 3; dx++) {
                            let differ = 0;
                            for (let y = Math.max(y0, 3); y < Math.min(y1, height - 3); y++) {
                                for (let x = Math.max(x0, 3); x < Math.min(x1, width - 3); x++) {
                                    if (Math.abs(ink(first, x, y) - ink(second, x + dx, y + dy)) > 96) differ++;
                                }
                            }

                            const far = Math.max(Math.abs(dx), Math.abs(dy));
                            // A band without text lines up at every shift; ties go to the smallest.
                            if (!best || differ < best.differ || differ === best.differ && far < best.far) {
                                best = { dx, dy, differ, far };
                            }
                        }
                    }

                    return best;
                };
                const bands = [];
                for (let band = 0; band < 6; band++) {
                    const [x0, x1] = [Math.floor(band * width / 6), Math.floor((band + 1) * width / 6)];
                    const [y0, y1] = [Math.floor(band * height / 6), Math.floor((band + 1) * height / 6)];
                    bands.push(bandShift(x0, x1, 0, height));
                    bands.push(bandShift(0, width, y0, y1));
                }

                return { inked, best: shifts[0], none: none.differ,
                    farthest: Math.max(...bands.map(band => band.far)),
                    left: bands.reduce((sum, band, index) => sum + (index % 2 === 0 ? band.differ : 0), 0),
                    across: bands.filter((band, index) => index % 2 === 0).map(band => band.dx).join(' ') };
            }
            """, new object[] { fromMirror, fromInput });
        var best = result.GetProperty("best");
        var (dx, dy) = (best.GetProperty("dx").GetInt32(), best.GetProperty("dy").GetInt32());
        var inked = result.GetProperty("inked").GetInt32();
        var none = result.GetProperty("none").GetInt32();
        var (farthest, left) = (result.GetProperty("farthest").GetInt32(), result.GetProperty("left").GetInt32());
        RecordMeasurement($"code-editor alignment {label}: best shift ({dx}, {dy}), {none} of {inked} inked pixels "
            + $"differ unshifted; each sixth lines up within {farthest} px, leaving {left} differing; across "
            + result.GetProperty("across").GetString());
        Assert.True(inked > 500, $"{label}: only {inked} inked pixels");
        Assert.True(Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1, $"{label}: the text lines up best shifted by ({dx}, {dy})");
        Assert.True(farthest <= 1, $"{label}: a sixth of the text lines up best shifted by {farthest} px");
    }

    private void AssertNoErrors()
    {
        Assert.Empty(ScriptErrors);
        Assert.Equal(_serverErrorsBefore, Fixture.ServerErrors.Count);
    }
}
