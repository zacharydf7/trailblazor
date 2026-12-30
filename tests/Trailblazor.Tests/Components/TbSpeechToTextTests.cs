using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbSpeechToTextTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;
    private readonly List<string> _said = [];
    private readonly List<SpeechToTextError> _errors = [];

    public TbSpeechToTextTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/speech-to-text.js");
    }

    private BunitJSModuleInterop Recognizes()
    {
        var handle = _module.SetupModule("attachSpeechToText", _ => true);
        handle.SetupVoid("start", _ => true).SetVoidResult();
        handle.SetupVoid("stop").SetVoidResult();
        handle.SetupVoid("record", _ => true).SetVoidResult();
        handle.SetupVoid("dispose").SetVoidResult();
        return handle;
    }

    private IRenderedComponent<TbSpeechToText> RenderButton(string? telemetryName = null, bool continuous = false) =>
        Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.OnText, text => _said.Add(text))
            .Add(button => button.OnError, error => _errors.Add(error)).Add(button => button.Language, "en-US")
            .Add(button => button.TelemetryName, telemetryName).Add(button => button.Continuous, continuous));

    [Fact]
    public void Render_ShouldStayHidden_WhenTheScriptHasntFoundSpeechRecognition()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderButton();

        Assert.True(cut.Find(".tb-speech-to-text").HasAttribute("hidden"));
        Assert.False(cut.Tb().SpeechToText("Dictate notes").IsAvailable);
    }

    [Fact]
    public void Render_ShouldNameTheButtonDictate_WhenGivenNoLabel()
    {
        Recognizes();

        var cut = Render<TbSpeechToText>();

        Assert.True(cut.Tb().SpeechToText("Dictate").IsAvailable);
    }

    [Fact]
    public async Task StartAsync_ShouldListenAndSayItIs_WhenPressed()
    {
        var handle = Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        Assert.True(button.IsListening);
        Assert.Equal(["en-US", false, 1, false], handle.Invocations["start"].Single().Arguments);
        await button.StopAsync();

        Assert.False(button.IsListening);
        Assert.Single(handle.Invocations["stop"]);
        Assert.Equal(["Listening", "Stopped listening"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Stopped_ShouldUnpressTheButtonAndSaySo_WhenTheBrowserStops()
    {
        Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        await button.StartAsync();
        await cut.InvokeAsync(() => events.Value.OnStopped(1));

        Assert.False(button.IsListening);
        Assert.Equal(["Listening", "Stopped listening"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Stopped_ShouldKeepTheButtonPressed_WhenAnEarlierRecognitionEndsLate()
    {
        Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        await button.StartAsync();
        await button.StopAsync();
        await button.StartAsync();
        await cut.InvokeAsync(() => events.Value.OnStopped(1));

        Assert.True(button.IsListening);
    }

    [Fact]
    public async Task Labels_ShouldWordTheAnnouncements_WhenGiven()
    {
        Recognizes();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Labels,
            new SpeechToTextLabels { Listening = "Dictating", Stopped = "Done dictating" }));
        var button = cut.Tb().SpeechToText("Dictate");

        await button.StartAsync();
        await button.StopAsync();

        Assert.Equal(["Dictating", "Done dictating"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Disabled_ShouldStopListening_WhenSetWhileListening()
    {
        var handle = Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        cut.Render(parameters => parameters.Add(speech => speech.Disabled, true));

        Assert.False(button.IsListening);
        Assert.Single(handle.Invocations["stop"]);
    }

    [Fact]
    public async Task SayInterimAsync_ShouldHandThePartialWordsToTheAppAndKeepListening_WhenOnInterimTextIsSet()
    {
        var handle = Recognizes();
        List<string> heard = [];
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.OnInterimText, text => heard.Add(text)).Add(button => button.Language, "en-US"));
        var button = cut.Tb().SpeechToText("Dictate notes");

        await Assert.ThrowsAsync<InvalidOperationException>(() => button.SayInterimAsync("Muddy"));
        await button.StartAsync();
        await button.SayInterimAsync("Muddy by");

        Assert.Equal(["Muddy by"], heard);
        Assert.True(button.IsListening);
        Assert.Equal(true, handle.Invocations["start"].Single().Arguments[3]);
    }

    [Fact]
    public async Task SayInterimAsync_ShouldReachTheNewCallback_WhenOnInterimTextIsSetAfterTheFirstRender()
    {
        Recognizes();
        List<string> heard = [];
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes"));
        cut.Render(parameters => parameters.Add(button => button.OnInterimText, text => heard.Add(text)));
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.SayInterimAsync("Muddy by");

        Assert.Equal(["Muddy by"], heard);
    }

    [Fact]
    public async Task StopAsync_ShouldClearThePartialWords_WhenListeningStopsBeforeThePhraseIsFinished()
    {
        Recognizes();
        List<string> heard = [];
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.Continuous, true).Add(button => button.OnInterimText, text => heard.Add(text))
            .Add(button => button.OnText, text => _said.Add(text)));
        var button = cut.Tb().SpeechToText("Dictate notes");
        await button.StartAsync();

        await button.SayInterimAsync("Muddy");
        await button.SayAsync("Muddy by the bridge");
        var afterPhrase = heard.ToList();
        await button.SayInterimAsync("Steep");
        await button.StopAsync();

        Assert.Equal(["Muddy"], afterPhrase);
        Assert.Equal(["Muddy", "Steep", ""], heard);
    }

    [Fact]
    public async Task SayAsync_ShouldHandThePhraseToTheApp_WhenListening()
    {
        Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");

        await Assert.ThrowsAsync<InvalidOperationException>(() => button.SayAsync("Muddy by the bridge"));
        await button.StartAsync();
        await button.SayAsync("Muddy by the bridge");

        Assert.Equal(["Muddy by the bridge"], _said);
    }

    [Fact]
    public async Task SayAsync_ShouldCountThePhraseOnceOnTextHasFinished_WhenTheHandlerIsSlow()
    {
        Recognizes();
        var handled = new TaskCompletionSource();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.OnText, (string _) => handled.Task));
        var button = cut.Tb().SpeechToText("Dictate notes");
        await button.StartAsync();

        var saying = button.SayAsync("Muddy by the bridge");
        var pending = cut.Find(".tb-speech-to-text").GetAttribute("data-heard");
        await cut.InvokeAsync(handled.SetResult);
        await saying;

        Assert.Equal(("0", "1"), (pending, cut.Find(".tb-speech-to-text").GetAttribute("data-heard")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SayAsync_ShouldEndListeningUnlessContinuous_WhenGivenContinuous(bool continuous)
    {
        Recognizes();
        var cut = RenderButton(continuous: continuous);
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.SayAsync("Muddy by the bridge");

        Assert.Equal(continuous, button.IsListening);
        Assert.Equal(continuous ? "true" : "false", cut.Find("button").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task SayAsync_ShouldFollowContinuousAsItWasAtStart_WhenContinuousChangesWhileListening()
    {
        Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        cut.Render(parameters => parameters.Add(stt => stt.Continuous, true));
        await button.SayAsync("Muddy by the bridge");

        Assert.False(button.IsListening);
    }

    [Fact]
    public async Task Errors_ShouldBeSaid_WhenTheAppDoesntHandleThem()
    {
        Recognizes();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.OnText, text => _said.Add(text))
            .Add(button => button.Labels, new() { Other = "Dictation failed." }));
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        string[] errors = ["not-allowed", "no-speech", "audio-capture", "network", "aborted", "bad-grammar"];
        foreach (var error in errors)
        {
            await cut.InvokeAsync(() => events.Value.OnError(error));
        }

        Assert.Equal(["The microphone isn't allowed.", "Nothing was heard.", "No microphone was found.",
            "Speech recognition couldn't be reached.", "Dictation failed."],
            Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Theory]
    [InlineData("start again")]
    [InlineData("wait ten seconds")]
    [InlineData("press Escape")]
    public async Task Errors_ShouldShowInATooltipUntilDismissed_WhenTheAppDoesntHandleThem(string dismissal)
    {
        var time = new FakeTimeProvider();
        Services.AddSingleton<TimeProvider>(time);
        Recognizes();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.OnText, text => _said.Add(text)));
        var dictate = cut.Tb().SpeechToText("Dictate notes");
        await dictate.StartAsync();
        Assert.Empty(cut.FindAll("[role=tooltip]"));

        await cut.InvokeAsync(() => ((DotNetObjectReference<SpeechToTextEvents>)JSInterop
            .Invocations["attachSpeechToText"].Single().Arguments[1]!).Value.OnError("not-allowed"));

        Assert.Equal(("The microphone isn't allowed.", "true"),
            (cut.Find("[role=tooltip]").TextContent.Trim(), cut.Find("[role=tooltip]").GetAttribute("data-open")));

        await (dismissal switch
        {
            "start again" => RestartAsync(),
            "wait ten seconds" => cut.InvokeAsync(() => time.Advance(TimeSpan.FromSeconds(10))),
            _ => cut.Find(".tb-tooltip-anchor").TriggerEventAsync("ontbtooltipdismiss", EventArgs.Empty),
        });

        Assert.Empty(cut.FindAll("[role=tooltip]"));

        async Task RestartAsync()
        {
            await dictate.StopAsync();
            await dictate.StartAsync();
        }
    }

    [Fact]
    public async Task Labels_ShouldWordWhyItStopped_WhenTheAppDoesntHandleErrors()
    {
        Recognizes();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.OnText, text => _said.Add(text)).Add(button => button.Labels, new()
            {
                NotAllowed = "Allow the microphone.", NoSpeech = "Say something.", NoMicrophone = "Plug in a microphone.",
                Network = "Check the connection.", Other = "Try again.",
            }));
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        foreach (var error in new[] { "not-allowed", "no-speech", "audio-capture", "network", "bad-grammar" })
        {
            await cut.InvokeAsync(() => events.Value.OnError(error));
        }

        Assert.Equal(["Allow the microphone.", "Say something.", "Plug in a microphone.", "Check the connection.",
            "Try again."], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Errors_ShouldReachTheApp_WhenRecognitionFails()
    {
        Recognizes();
        var cut = RenderButton();
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        foreach (var error in new[] { "not-allowed", "no-speech", "audio-capture", "network", "aborted" })
        {
            await cut.InvokeAsync(() => events.Value.OnError(error));
        }

        Assert.Equal([SpeechToTextError.NotAllowed, SpeechToTextError.NoSpeech, SpeechToTextError.NoMicrophone,
            SpeechToTextError.Network, SpeechToTextError.Other], _errors);
        Assert.Empty(Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    private IRenderedComponent<TbSpeechToText> RenderRecorder(
        Func<SpeechRecording, CancellationToken, Task<string>> recognize, bool handlesErrors = false) =>
        Render<TbSpeechToText>(parameters =>
        {
            parameters.Add(button => button.Label, "Dictate notes")
                .Add(button => button.OnText, text => _said.Add(text)).Add(button => button.Recognize, recognize);
            if (handlesErrors)
            {
                parameters.Add(button => button.OnError, error => _errors.Add(error));
            }
        });

    [Fact]
    public async Task RecordAsync_ShouldHandRecognizeTheRecordingAndOnTextItsText_WhenGivenRecognize()
    {
        var handle = Recognizes();
        List<byte[]> recordings = [];
        string? contentType = null;
        var cut = RenderRecorder(async (recording, _) =>
        {
            using var audio = new MemoryStream();
            await recording.Audio.CopyToAsync(audio);
            recordings.Add(audio.ToArray());
            contentType = recording.ContentType;
            return " Muddy by the bridge ";
        });
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.RecordAsync([1, 2, 3]);

        Assert.Equal(true, JSInterop.Invocations["attachSpeechToText"].Single().Arguments[2]);
        Assert.Equal([1, 60_000d, 10_485_760L], handle.Invocations["record"].Single().Arguments);
        Assert.Equal([1, 2, 3], Assert.Single(recordings));
        Assert.Equal("audio/webm", contentType);
        Assert.Equal(["Muddy by the bridge"], _said);
        Assert.False(button.IsListening);
        Assert.Equal(["Listening", "Stopped listening", "Recognizing speech"],
            Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task RecordAsync_ShouldShowTheButtonBusyAndTakeNoPress_WhenRecognizeIsRunning()
    {
        var handle = Recognizes();
        var answer = new TaskCompletionSource<string>();
        var cut = RenderRecorder((_, _) => answer.Task);
        var button = cut.Tb().SpeechToText("Dictate notes");
        await button.StartAsync();

        var recording = button.RecordAsync([1]);
        var busy = cut.Find("button").GetAttribute("aria-busy");
        await cut.Find("button").ClickAsync(new MouseEventArgs { Detail = 1 });
        var pressedWhileBusy = button.IsListening;
        await cut.InvokeAsync(() => answer.SetResult("Muddy"));
        await recording;

        Assert.Equal(("true", false), (busy, pressedWhileBusy));
        Assert.Single(handle.Invocations["record"]);
        Assert.Null(cut.Find("button").GetAttribute("aria-busy"));
        Assert.Equal(["Muddy"], _said);
    }

    [Fact]
    public async Task RecordAsync_ShouldSayRecognitionFailedAndFreeTheButton_WhenRecognizeThrows()
    {
        Recognizes();
        var cut = RenderRecorder((_, _) => Task.FromException<string>(new HttpRequestException("Unreachable")));
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.RecordAsync([1]);

        Assert.Empty(_said);
        Assert.Null(cut.Find("button").GetAttribute("aria-busy"));
        Assert.Equal("Speech recognition failed.", Services.GetRequiredService<FakeAnnouncer>().Polite[^1]);
    }

    [Fact]
    public async Task RecordAsync_ShouldCountTraceTimeSayAndLogTheFailure_WhenRecognizeThrows()
    {
        Recognizes();
        var logs = new FakeLogCollector();
        Services.AddLogging(logging => logging.AddProvider(new FakeLoggerProvider(logs)));
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.TelemetryName, "trail-notes")
            .Add(button => button.Recognize, (_, _) => Task.FromException<string>(new HttpRequestException("Down"))));
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.RecordAsync([1]);

        Assert.Equal("System.Net.Http.HttpRequestException",
            Assert.Single(telemetry.Failed("trail-notes", "recognize")).ErrorType);
        Assert.Equal("failed", Assert.Single(telemetry.Loads("trail-notes", "recognize")).Outcome);
        Assert.Equal("failed", Assert.Single(telemetry.Spans("trail-notes")).GetTagItem("trailblazor.outcome"));
        Assert.Equal("Speech recognition failed.", Services.GetRequiredService<FakeAnnouncer>().Polite[^1]);
        Assert.Equal("SpeechNotRecognized", Assert.Single(logs.GetSnapshot()).Id.Name);
    }

    [Fact]
    public async Task RecordAsync_ShouldTimeTheRecognitionAsSucceeded_WhenRecognizeReturnsText()
    {
        Recognizes();
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.TelemetryName, "trail-notes")
            .Add(button => button.Recognize, (_, _) => Task.FromResult("Muddy by the bridge")));
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.RecordAsync([1]);

        Assert.Equal("succeeded", Assert.Single(telemetry.Loads("trail-notes", "recognize")).Outcome);
        Assert.Empty(telemetry.Failed("trail-notes"));
    }

    [Fact]
    public async Task RecordAsync_ShouldRaiseOnError_WhenRecognizeFindsNoWordsOrThrows()
    {
        Recognizes();
        var answers = new Queue<Task<string>>([Task.FromResult("  "),
            Task.FromException<string>(new HttpRequestException("Unreachable"))]);
        var cut = RenderRecorder((_, _) => answers.Dequeue(), handlesErrors: true);
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.RecordAsync([1]);
        await button.StartAsync();
        await button.RecordAsync([2]);

        Assert.Equal([SpeechToTextError.NoSpeech, SpeechToTextError.Other], _errors);
        Assert.Empty(_said);
    }

    [Fact]
    public async Task RecordAsync_ShouldNotReachRecognize_WhenTheRecordingIsLargerThanMaxRecordingSize()
    {
        Recognizes();
        var called = false;
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.MaxRecordingSize, 2).Add(button => button.Recognize, (_, _) =>
            {
                called = true;
                return Task.FromResult("Muddy");
            }));
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        await button.RecordAsync([1, 2, 3]);

        Assert.False(called);
        Assert.Equal("Speech recognition failed.", Services.GetRequiredService<FakeAnnouncer>().Polite[^1]);
    }

    [Fact]
    public async Task DisposeAsync_ShouldCancelRecognize_WhenTheButtonGoesAwayWhileItRuns()
    {
        Recognizes();
        var token = CancellationToken.None;
        var cut = RenderRecorder(async (_, given) =>
        {
            token = given;
            await Task.Delay(Timeout.Infinite, given);
            return "Muddy";
        });
        var button = cut.Tb().SpeechToText("Dictate notes");
        await button.StartAsync();

        var recording = button.RecordAsync([1]);
        await DisposeComponentsAsync();
        await recording;

        Assert.True(token.IsCancellationRequested);
        Assert.Empty(_said);
        Assert.DoesNotContain("Speech recognition failed.", Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Recorded_ShouldUnpressTheButtonAndSaySo_WhenRecordingReachesItsLimit()
    {
        Recognizes();
        var cut = RenderRecorder((_, _) => Task.FromResult("Muddy"));
        var button = cut.Tb().SpeechToText("Dictate notes");
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        await button.StartAsync();
        await cut.InvokeAsync(() => events.Value.OnRecorded(1, null, ""));

        Assert.False(button.IsListening);
        Assert.Equal(["Listening", "Stopped listening"], Services.GetRequiredService<FakeAnnouncer>().Polite);
    }

    [Fact]
    public async Task Recorded_ShouldIgnoreTheRecording_WhenItsSessionWasHandedOverOrNeverRecorded()
    {
        Recognizes();
        var calls = 0;
        var cut = RenderRecorder((_, _) => Task.FromResult($"Call {++calls}"));
        var button = cut.Tb().SpeechToText("Dictate notes");
        var events = (DotNetObjectReference<SpeechToTextEvents>)JSInterop.Invocations["attachSpeechToText"]
            .Single().Arguments[1]!;

        await button.StartAsync();
        await button.RecordAsync([1]);
        await cut.InvokeAsync(() => events.Value.OnRecorded(1, new RecordedAudio([2]), "audio/webm"));
        await cut.InvokeAsync(() => events.Value.OnRecorded(7, new RecordedAudio([3]), "audio/webm"));

        Assert.Equal(1, calls);
        Assert.Equal(["Call 1"], _said);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(30 * 24 * 60 * 60 * 1000L)]
    public async Task StartAsync_ShouldRecordWithNoLengthLimit_WhenGivenAnEndlessMaxRecordingLength(
        long milliseconds)
    {
        var handle = Recognizes();
        var cut = Render<TbSpeechToText>(parameters => parameters.Add(button => button.Label, "Dictate notes")
            .Add(button => button.MaxRecordingLength, TimeSpan.FromMilliseconds(milliseconds))
            .Add(button => button.Recognize, (_, _) => Task.FromResult("Muddy")));

        await cut.Tb().SpeechToText("Dictate notes").StartAsync();

        Assert.Null(handle.Invocations["record"].Single().Arguments[1]);
    }

    [Fact]
    public async Task Recognize_ShouldTakeEffectOnceTheButtonStops_WhenSetAfterTheFirstRender()
    {
        var handle = Recognizes();
        var cut = RenderButton();
        var button = cut.Tb().SpeechToText("Dictate notes");

        await button.StartAsync();
        cut.Render(parameters => parameters.Add(speech => speech.Recognize, (_, _) => Task.FromResult("Muddy")));
        var attachedWhileListening = JSInterop.Invocations["attachSpeechToText"].Count;
        await button.StopAsync();
        await button.StartAsync();
        await button.RecordAsync([1]);

        Assert.Equal(1, attachedWhileListening);
        Assert.Equal([false, true], JSInterop.Invocations["attachSpeechToText"].Select(call => call.Arguments[2]));
        Assert.Single(handle.Invocations["record"]);
        Assert.Equal(["Muddy"], _said);
    }

    [Fact]
    public async Task RecordAsync_ShouldThrow_WhenTheButtonListensThroughTheBrowser()
    {
        Recognizes();
        var button = RenderButton().Tb().SpeechToText("Dictate notes");
        await button.StartAsync();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => button.RecordAsync([1]));

        Assert.Equal("The dictation button listens through the browser's speech recognition; it records only with "
            + "Recognize. Hand it a phrase with SayAsync.", thrown.Message);
    }

    [Fact]
    public async Task SayAsync_ShouldThrow_WhenTheButtonRecordsForRecognize()
    {
        Recognizes();
        var button = RenderRecorder((_, _) => Task.FromResult("Muddy")).Tb().SpeechToText("Dictate notes");
        await button.StartAsync();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => button.SayAsync("Muddy"));

        Assert.Equal("The dictation button records for Recognize; hand it audio with RecordAsync.", thrown.Message);
    }

    [Fact]
    public void TelemetryName_ShouldCountNothingShown_WhenTheButtonStaysHidden()
    {
        using var shown = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.shown");
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        RenderButton(telemetryName: "notes-dictation");

        Assert.Empty(shown.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task TelemetryName_ShouldCountItShownAndEachStartAndStop_WhenGiven()
    {
        var meters = Services.GetRequiredService<IMeterFactory>();
        using var shown = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.shown");
        using var used = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.used");
        Recognizes();
        var cut = RenderButton(telemetryName: "notes-dictation");

        await cut.Tb().SpeechToText("Dictate notes").StartAsync();
        await cut.Tb().SpeechToText("Dictate notes").StopAsync();

        Assert.Single(shown.GetMeasurementSnapshot());
        Assert.Equal(["start", "stop"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }
}
