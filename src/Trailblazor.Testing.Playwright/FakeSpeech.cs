using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>Stands in for the browser's speech recognition and microphone, which a test browser doesn't really have,
/// so a test can hand a <c>TbSpeechToText</c> what it hears with <see cref="TbSpeechToTextLocator.SayAsync"/> or
/// <see cref="TbSpeechToTextLocator.SayInterimAsync"/>, or what it records with
/// <see cref="TbSpeechToTextLocator.RecordAsync"/>.</summary>
public static class FakeSpeech
{
    // Like the browser's, one recognition listens at a time, and it ends after one phrase unless continuous.
    // data-tb-fake-listening on <html> is 1 while one listens and 0 otherwise, and data-tb-fake-recording counts the
    // recorders recording. A refused microphone fails both, as a browser's does.
    private const string Script = """
        (() => {
            const listening = [];
            const recording = [];
            let refused = false;
            const mark = () => document.documentElement.dataset.tbFakeListening = String(listening.length);
            const markRecording = () => document.documentElement.dataset.tbFakeRecording = String(recording.length);
            class FakeSpeechRecognition {
                start() {
                    if (refused) {
                        setTimeout(() => {
                            this.onerror?.({ error: 'not-allowed' });
                            this.onend?.();
                        });
                        return;
                    }

                    listening.forEach(other => other.end());
                    listening.push(this);
                    mark();
                }
                stop() { this.end(); }
                abort() { this.end(); }
                end() {
                    const at = listening.indexOf(this);
                    if (at >= 0) {
                        listening.splice(at, 1);
                        mark();
                        this.onend?.();
                    }
                }
            }
            window.SpeechRecognition = window.webkitSpeechRecognition = FakeSpeechRecognition;
            // Records nothing until handed audio, and hands it over as one chunk when stopped.
            class FakeMediaRecorder {
                constructor() {
                    this.mimeType = 'audio/webm';
                    this.state = 'inactive';
                    this.audio = new Uint8Array(0);
                }
                start() {
                    this.state = 'recording';
                    recording.push(this);
                    markRecording();
                }
                stop() {
                    if (this.state === 'inactive') {
                        return;
                    }

                    this.state = 'inactive';
                    recording.splice(recording.indexOf(this), 1);
                    markRecording();
                    setTimeout(() => {
                        this.ondataavailable?.({ data: new Blob([this.audio], { type: this.mimeType }) });
                        this.onstop?.();
                    });
                }
            }
            window.MediaRecorder = FakeMediaRecorder;
            const getUserMedia = async () => {
                if (refused) {
                    throw new DOMException('The microphone was refused.', 'NotAllowedError');
                }

                return { getTracks: () => [{ stop() {} }] };
            };
            if (navigator.mediaDevices) {
                navigator.mediaDevices.getUserMedia = getUserMedia;
            } else {
                Object.defineProperty(navigator, 'mediaDevices', { value: { getUserMedia }, configurable: true });
            }
            window.trailblazorFakeSpeech = {
                refuseMicrophone() {
                    refused = true;
                },
                record(audio) {
                    const recorder = recording[recording.length - 1];
                    recorder.audio = Uint8Array.from(atob(audio), letter => letter.charCodeAt(0));
                },
                sayInterim(text) {
                    listening[0].onresult?.({ resultIndex: 0,
                        results: [Object.assign([{ transcript: text, confidence: 0.5 }], { isFinal: false })] });
                    return true;
                },
                say(text) {
                    const recognition = listening[0];
                    recognition.onresult?.({ resultIndex: 0,
                        results: [Object.assign([{ transcript: text, confidence: 1 }], { isFinal: true })] });
                    const continuous = recognition.continuous;
                    if (!continuous) {
                        recognition.end();
                    }
                    return continuous;
                },
            };
        })();
        """;

    /// <summary>Replaces the browser's speech recognition on this page, in every browser, with one that hears only
    /// what <see cref="TbSpeechToTextLocator.SayAsync"/> and <see cref="TbSpeechToTextLocator.SayInterimAsync"/> hand
    /// it, and its microphone with one that records only what <see cref="TbSpeechToTextLocator.RecordAsync"/> hands
    /// it. Call it before the page opens the app, or reload the page after.</summary>
    public static Task UseFakeSpeechAsync(this IPage page)
    {
        // Playwright later changed AddInitScriptAsync's return type, so a direct call compiled against this
        // package's minimum version throws MissingMethodException on newer ones; reflection works on both.
        var add = typeof(IPage).GetMethod(nameof(IPage.AddInitScriptAsync), [typeof(string), typeof(string)])!;
        return (Task)add.Invoke(page, [Script, null])!;
    }

    /// <summary>Makes the fake microphone refuse, as when the person blocks it, until the page reloads: starting a
    /// <c>TbSpeechToText</c> then fails as not allowed, through the browser's speech recognition or for
    /// <c>Recognize</c>. Needs <see cref="UseFakeSpeechAsync"/> on the page.</summary>
    public static async Task RefuseMicrophoneAsync(this IPage page)
    {
        if (!await page.EvaluateAsync<bool>("() => 'trailblazorFakeSpeech' in window"))
        {
            throw new InvalidOperationException(NoFake);
        }

        await page.EvaluateAsync("() => trailblazorFakeSpeech.refuseMicrophone()");
    }

    internal const string NoFake = "The page isn't using fake speech; call page.UseFakeSpeechAsync() before the page "
        + "opens the app, or reload the page after.";
}
