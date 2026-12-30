using System.Text;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class SpeechToTextTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    // A test browser has no microphone, so a fake recognizer stands in, and window.say hands it a phrase. Like a real
    // one, it ends after that phrase unless continuous.
    private const string FakeRecognition = """
        window.SpeechRecognition = class {
            start() {
                window.say = text => {
                    this.onresult({ resultIndex: 0,
                        results: [Object.assign([{ transcript: text }], { isFinal: true })] });
                    if (!this.continuous) {
                        this.onend?.();
                    }
                };
            }
            stop() { this.onend?.(); }
            abort() { this.onend?.(); }
        };
        """;

    private async Task<IPage> OpenWithAsync(string browser, string script)
    {
        var page = await OpenAsync(browser, "/examples/speech-to-text");
        await page.AddInitScriptAsync(script);
        await page.ReloadAsync();
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SpeechToText_ShouldFillTheFieldFromWhatIsSaid_WhenListening(string browser)
    {
        var page = await OpenWithAsync(browser, FakeRecognition);
        var dictate = page.Tb().SpeechToText("Dictate notes");

        await dictate.Button.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(dictate.Button).ToHaveAttributeAsync("aria-pressed", "true");
        await page.EvaluateAsync("() => window.say('Muddy by the bridge')");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" }))
            .ToHaveValueAsync("Muddy by the bridge");
        await Expect(dictate.Button).ToHaveAttributeAsync("aria-pressed", "false");
        await page.Keyboard.PressAsync("Enter");
        await Expect(dictate.Button).ToHaveAttributeAsync("aria-pressed", "true");
        await page.Keyboard.PressAsync("Enter");

        await Expect(dictate.Button).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SpeechToText_ShouldKeepListening_WhenStartedAgainBeforeTheLastStopEnds(string browser)
    {
        // Like a real one, this recognizer ends a moment after it's asked to stop.
        var page = await OpenWithAsync(browser, FakeRecognition
            .Replace("stop() { this.onend?.(); }", "stop() { setTimeout(() => this.onend?.(), 300); }")
            .Replace("abort() { this.onend?.(); }", "abort() { setTimeout(() => this.onend?.(), 300); }"));
        var dictate = page.Tb().SpeechToText("Dictate notes");

        await dictate.Button.ClickAsync();
        await dictate.Button.ClickAsync();
        await dictate.Button.ClickAsync();
        await page.WaitForTimeoutAsync(600);

        await Expect(dictate.Button).ToHaveAttributeAsync("aria-pressed", "true");
        await page.EvaluateAsync("() => window.say('Muddy by the bridge')");
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" }))
            .ToHaveValueAsync("Muddy by the bridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SayAsync_ShouldHandTheAppAPhraseAndWaitForTheStop_WhenThePageUsesFakeSpeech(string browser)
    {
        var page = await OpenAsync(browser, "/examples/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        var dictate = page.Tb().SpeechToText("Dictate notes");
        Assert.Equal("The dictation button isn't listening; call StartAsync first.",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => dictate.SayAsync("Muddy"))).Message);

        await dictate.StartAsync();
        await dictate.SayAsync("Muddy by the bridge");

        Assert.False(await dictate.IsListeningAsync());
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" }))
            .ToHaveValueAsync("Muddy by the bridge");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SayInterimAsync_ShouldShowTheWordsSoFar_WhenTheAppHandlesOnInterimText(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        var dictate = page.Tb().SpeechToText("Dictate log");
        await dictate.StartAsync();

        await dictate.SayInterimAsync("Mile");
        await Expect(page.GetByTestId("heard")).ToHaveTextAsync("Mile");
        await dictate.SayAsync("Mile one.");

        await Expect(page.GetByTestId("heard")).ToHaveTextAsync("");
        var log = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail log" });
        Assert.Equal("Mile one.", await log.InputValueAsync());
        Assert.True(await dictate.IsListeningAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SayAsync_ShouldKeepListening_WhenTheButtonIsContinuous(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        var dictate = page.Tb().SpeechToText("Dictate log");

        var log = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail log" });

        await dictate.StartAsync();
        await dictate.SayAsync("Mile one.");
        Assert.Equal("Mile one.", await log.InputValueAsync());
        await dictate.SayAsync("Mile two.");

        Assert.True(await dictate.IsListeningAsync());
        Assert.Equal("Mile one. Mile two.", await log.InputValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SayAsync_ShouldReachOnlyTheButtonStartedLast_WhenAnotherWasListening(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        var (log, notes) = (page.Tb().SpeechToText("Dictate log"), page.Tb().SpeechToText("Dictate notes"));
        await log.StartAsync();

        await notes.StartAsync();

        // As in a browser, one recognition listens at a time, so the log's stopped.
        Assert.Equal("The dictation button isn't listening; call StartAsync first.",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => log.SayAsync("Mile one."))).Message);
        await notes.SayAsync("Muddy by the bridge.");
        Assert.Equal("", await page.GetByRole(AriaRole.Textbox, new() { Name = "Trail log" }).InputValueAsync());
        Assert.Equal("Muddy by the bridge.",
            await page.GetByRole(AriaRole.Textbox, new() { Name = "Trail notes" }).InputValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SayAsync_ShouldSayWhatToCall_WhenThePageHasNoFakeSpeech(string browser)
    {
        var page = await OpenWithAsync(browser, FakeRecognition);
        var dictate = page.Tb().SpeechToText("Dictate notes");
        await dictate.StartAsync();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => dictate.SayAsync("Muddy"));

        Assert.Equal("The page isn't using fake speech; call page.UseFakeSpeechAsync() before the page opens the "
            + "app, or reload the page after.", thrown.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RecordAsync_ShouldPutTheRecognizersTextThroughOnText_WhenTheBrowserRecognizesNoSpeech(
        string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.AddInitScriptAsync("delete window.SpeechRecognition; delete window.webkitSpeechRecognition;");
        await page.ReloadAsync();
        var memo = page.Tb().SpeechToText("Dictate memo");

        await memo.StartAsync();
        await memo.RecordAsync(Encoding.UTF8.GetBytes("Washout past the ford."));

        Assert.False(await memo.IsListeningAsync());
        Assert.Equal("Washout past the ford. (audio/webm)",
            await page.GetByRole(AriaRole.Textbox, new() { Name = "Trail memo" }).InputValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SpeechToText_ShouldStopRecording_WhenMaxRecordingLengthPasses(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        var brief = page.Tb().SpeechToText("Dictate brief memo");

        await brief.StartAsync();

        await Expect(brief.Button).ToHaveAttributeAsync("aria-pressed", "false");
        await page.Tb().Announcements.ExpectAnnouncedAsync("Stopped listening");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RecordAsync_ShouldLeaveOutAudioPastMaxRecordingSize_WhenGivenMore(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        var small = page.Tb().SpeechToText("Dictate small memo");
        var memo = page.GetByRole(AriaRole.Textbox, new() { Name = "Trail memo" });

        await small.StartAsync();
        await small.RecordAsync(Encoding.UTF8.GetBytes("Washout past the ford."));
        // Left out in the browser, so nothing reaches the server to refuse.
        Assert.Equal("", await memo.InputValueAsync());
        Assert.Equal(0, await page.Tb().Announcements.Polite.Filter(new() { HasText = "Speech recognition failed." })
            .CountAsync());
        await small.StartAsync();
        await small.RecordAsync(Encoding.UTF8.GetBytes("Ford out."));

        Assert.Equal("Ford out. (audio/webm)", await memo.InputValueAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SpeechToText_ShouldHideTheRecordingButton_WhenTheBrowserCantRecord(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.AddInitScriptAsync("delete window.MediaRecorder;");
        await page.ReloadAsync();

        var memo = page.Locator(".tb-speech-to-text")
            .Filter(new() { Has = page.Locator("[aria-label='Dictate memo']") });
        await Expect(memo).ToHaveAttributeAsync("data-ready", "");
        Assert.False(await page.Tb().SpeechToText("Dictate memo").IsAvailableAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RefuseMicrophoneAsync_ShouldHaveTheButtonSaySo_WhenStarted(string browser)
    {
        var page = await OpenAsync(browser, "/speech-to-text");
        await page.UseFakeSpeechAsync();
        await page.ReloadAsync();
        await page.RefuseMicrophoneAsync();
        var (memo, notes) = (page.Tb().SpeechToText("Dictate memo"), page.Tb().SpeechToText("Dictate notes"));
        var reason = page.GetByRole(AriaRole.Tooltip, new() { Name = "The microphone isn't allowed." });

        await memo.Button.ClickAsync();
        await Expect(page.Tb().Announcements.Polite.Filter(new() { HasText = "The microphone isn't allowed." }))
            .ToHaveCountAsync(1);
        await Expect(reason).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(reason).ToHaveCountAsync(0);
        await notes.Button.ClickAsync();

        await Expect(page.Tb().Announcements.Polite.Filter(new() { HasText = "The microphone isn't allowed." }))
            .ToHaveCountAsync(2);
        await Expect(reason).ToBeVisibleAsync();
        await Expect(memo.Button).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(notes.Button).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SpeechToText_ShouldStayHidden_WhenTheBrowserRecognizesNoSpeech(string browser)
    {
        var page = await OpenWithAsync(browser,
            "delete window.SpeechRecognition; delete window.webkitSpeechRecognition;");

        // The page has more than one dictation button; this waits for the one the test reads.
        var notes = page.Locator(".tb-speech-to-text").Filter(new() { Has = page.Locator("[aria-label='Dictate notes']") });
        await Expect(notes).ToHaveAttributeAsync("data-ready", "");
        Assert.False(await page.Tb().SpeechToText("Dictate notes").IsAvailableAsync());
    }
}
