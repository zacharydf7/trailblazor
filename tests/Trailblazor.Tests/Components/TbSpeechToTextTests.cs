using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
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
