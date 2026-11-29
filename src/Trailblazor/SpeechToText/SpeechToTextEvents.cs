using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

// Hears the browser's recognition and the recordings made for Recognize, so the public component needn't expose
// [JSInvokable] methods. The button's id lets the bUnit helper find these events.
internal sealed class SpeechToTextEvents(Func<Exception, Task> onException, string buttonId, Func<string, Task> onText,
    Func<string, Task> onInterimText, Func<string, Task> onError, Func<int, Task> onStopped,
    Func<int, IJSStreamReference?, string, Task> onRecorded, Func<int?> sessionAPhraseEnds, Func<int?> sessionRecorded)
    : ScriptListener(onException)
{
    public string ButtonId => buttonId;

    // The session the next phrase ends, or null if none does (recognition without Continuous stops after one phrase).
    public int? SessionAPhraseEnds => sessionAPhraseEnds();

    // The session being recorded for Recognize, or null while it isn't recording.
    public int? SessionRecorded => sessionRecorded();

    [JSInvokable]
    public Task OnText(string text) => Run(() => onText(text));

    [JSInvokable]
    public Task OnInterimText(string text) => Run(() => onInterimText(text));

    [JSInvokable]
    public Task OnError(string error) => Run(() => onError(error));

    [JSInvokable]
    public Task OnStopped(int session) => Run(() => onStopped(session));

    [JSInvokable]
    public Task OnRecorded(int session, IJSStreamReference? recording, string contentType) =>
        Run(() => onRecorded(session, recording, contentType));
}
