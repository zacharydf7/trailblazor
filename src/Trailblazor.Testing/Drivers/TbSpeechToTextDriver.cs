using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbSpeechToText</c>, found by its button's <c>Label</c>.</summary>
public sealed class TbSpeechToTextDriver
{
    private readonly Func<IElement> _find;
    private readonly ScriptCalls _scripts;

    internal TbSpeechToTextDriver(Func<IElement> find, ScriptCalls scripts) => (_find, _scripts) = (find, scripts);

    /// <summary>The speech to text, around its button.</summary>
    public IElement Element => _find().Closest(".tb-speech-to-text")!;

    /// <summary>Whether the button shows, which it does where the browser recognizes speech or, with <c>Recognize</c>,
    /// can record.</summary>
    public bool IsAvailable => _find().Closest(".tb-speech-to-text")?.HasAttribute("hidden") == false;

    /// <summary>Whether it is listening.</summary>
    public bool IsListening => _find().GetAttribute("aria-pressed") == "true";

    /// <summary>Presses the button to start listening. Throws while it's listening already, or hidden.</summary>
    public Task StartAsync() => PressAsync(listening: false);

    /// <summary>Presses the button to stop listening. Throws while it isn't listening.</summary>
    public Task StopAsync() => PressAsync(listening: true);

    /// <summary>Hands this phrase to the app as the browser would on hearing it, which raises <c>OnText</c>. Without
    /// <c>Continuous</c> it then stops listening, as the browser does after one phrase. Throws while it isn't
    /// listening, or when it records for <c>Recognize</c>; start it with <see cref="StartAsync"/> first.</summary>
    public async Task SayAsync(string text)
    {
        var events = BrowserRecognition();
        await _scripts.InvokeAsync(async () =>
        {
            var ends = events.SessionAPhraseEnds;
            await events.OnText(text);
            if (ends is { } session)
            {
                await events.OnStopped(session);
            }
        });
    }

    /// <summary>Hands the app these words as the browser would while it's still recognizing a phrase, which raises
    /// <c>OnInterimText</c>, and returns once the app has handled them; it keeps listening. Throws while it isn't
    /// listening, or when it records for <c>Recognize</c>; start it with <see cref="StartAsync"/> first.</summary>
    public async Task SayInterimAsync(string text)
    {
        var events = BrowserRecognition();
        await _scripts.InvokeAsync(() => events.OnInterimText(text));
    }

    /// <summary>Hands the button this audio as what the microphone recorded, and presses it to stop recording, which
    /// hands the recording to <c>Recognize</c>, with the content type <c>audio/webm</c>. Returns once the app has
    /// handled the text it returned. Empty audio isn't handed over, and only stops the button. Throws while it isn't recording; give it a
    /// <c>Recognize</c> and start it with <see cref="StartAsync"/> first.</summary>
    public async Task RecordAsync(byte[] audio)
    {
        var events = Listening();
        if (events.SessionRecorded is not { } session)
        {
            throw new InvalidOperationException("The dictation button listens through the browser's speech "
                + "recognition; it records only with Recognize. Hand it a phrase with SayAsync.");
        }

        await PressAsync(listening: true);
        await _scripts.InvokeAsync(() =>
            events.OnRecorded(session, audio.Length == 0 ? null : new RecordedAudio(audio), "audio/webm"));
    }

    private SpeechToTextEvents BrowserRecognition()
    {
        var events = Listening();
        return events.SessionRecorded is null ? events : throw new InvalidOperationException("The dictation button "
            + "records for Recognize; hand it audio with RecordAsync.");
    }

    private SpeechToTextEvents Listening() => IsListening ? _scripts.SpeechToText(_find())
        : throw new InvalidOperationException("The dictation button isn't listening; call StartAsync first.");

    private async Task PressAsync(bool listening)
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException("The dictation button is hidden; it stays hidden until its script "
                + "finds the browser's speech recognition or, with Recognize, a way to record.");
        }

        if (IsListening != listening)
        {
            throw new InvalidOperationException(listening ? "The dictation button isn't listening."
                : "The dictation button is listening already.");
        }

        await _find().ClickAsync(new MouseEventArgs { Detail = 1 });
    }
}
