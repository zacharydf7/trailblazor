import { callDotNet } from './dotnet-call.js';
import { viewOf } from './pages.js';
import { keepHandle } from './handles.js';

// The browser's speech recognition, under its standard name or Safari's and Chrome's prefixed one.
const Recognition = () => window.SpeechRecognition ?? window.webkitSpeechRecognition;

// Whether this window can record from a microphone.
const canRecord = view => !!(view.MediaRecorder && view.navigator.mediaDevices?.getUserMedia);

// Why the microphone couldn't be had, in the words the browser's speech recognition uses.
const microphoneError = error => ({
    NotAllowedError: 'not-allowed', SecurityError: 'not-allowed', NotFoundError: 'audio-capture',
    NotReadableError: 'audio-capture', OverconstrainedError: 'audio-capture',
})[error?.name] ?? 'other';

// Unhooks a recognition's handlers before aborting it, so its late events can't touch the next one.
const letGo = recognition => {
    if (recognition) {
        recognition.onresult = recognition.onerror = recognition.onend = null;
        recognition.abort();
    }
};

// Listens while asked to, through the browser's speech recognition or, with `records`, by recording for the app's
// recognizer, and tells .NET what it hears and when it stops. Returns null where the browser can't, so the button
// stays hidden.
export function attachSpeechToText(root, events, records) {
    // Blazor passes null for an element that was removed before this call arrived.
    if (!root) {
        return null;
    }

    // Ready either way, so a test can wait for the script to have looked.
    root.dataset.ready = '';
    if (records ? !canRecord(viewOf(root)) : !Recognition()) {
        return null;
    }

    let recognition = null;
    // Each recording under way or stopping, until it has handed its audio over, with how to stop it and throw it away.
    const recordings = new Set();

    return keepHandle(root, {
        start(language, continuous, session, interim) {
            letGo(recognition);
            const current = recognition = new (Recognition())();
            current.lang = language || document.documentElement.lang || navigator.language;
            current.continuous = continuous;
            current.interimResults = interim;
            current.onresult = event => {
                let heard = '';
                for (let index = event.resultIndex; index < event.results.length; index++) {
                    const result = event.results[index];
                    if (result.isFinal) {
                        callDotNet(events, 'OnText', result[0].transcript.trim());
                    } else {
                        heard += result[0].transcript;
                    }
                }

                if (interim && heard.trim()) {
                    callDotNet(events, 'OnInterimText', heard.trim());
                }
            };
            current.onerror = event => callDotNet(events, 'OnError', event.error);
            current.onend = () => {
                recognition = null;
                callDotNet(events, 'OnStopped', session);
            };
            current.start();
        },
        // Records until stopped, `milliseconds` pass (null for no limit) or the next chunk would pass `bytes`, then
        // hands the recording to .NET as a stream.
        record(session, milliseconds, bytes) {
            // Until the microphone is allowed, there is nothing to stop but the wait.
            const current = {
                stop() {
                    recordings.delete(current);
                },
                throwAway() {
                    recordings.delete(current);
                },
            };
            recordings.add(current);
            const view = viewOf(root);
            const failed = error => {
                if (recordings.delete(current)) {
                    callDotNet(events, 'OnError', error);
                    callDotNet(events, 'OnStopped', session);
                }
            };
            const startRecorder = (stream, release) => {
                const recorder = new view.MediaRecorder(stream);
                const chunks = [];
                let size = 0;
                let full = false;
                const end = () => {
                    if (recorder.state !== 'inactive') {
                        recorder.stop();
                    }
                };
                const timer = milliseconds === null ? undefined : setTimeout(end, milliseconds);
                current.stop = end;
                current.throwAway = () => {
                    recorder.ondataavailable = recorder.onstop = recorder.onerror = null;
                    clearTimeout(timer);
                    end();
                    release();
                    recordings.delete(current);
                };
                // A chunk past the limit and every one after it are left out, which still leaves audio that plays.
                recorder.ondataavailable = event => {
                    if (full || size + event.data.size > bytes) {
                        full = true;
                        end();
                        return;
                    }

                    size += event.data.size;
                    chunks.push(event.data);
                };
                recorder.onerror = () => callDotNet(events, 'OnError', 'audio-capture');
                recorder.onstop = () => {
                    clearTimeout(timer);
                    release();
                    recordings.delete(current);
                    callDotNet(events, 'OnRecorded', session,
                        size ? DotNet.createJSStreamReference(new Blob(chunks)) : null, recorder.mimeType);
                };
                recorder.start(1000);
            };

            view.navigator.mediaDevices.getUserMedia({ audio: true }).then(stream => {
                const release = () => stream.getTracks().forEach(track => track.stop());
                if (!recordings.has(current)) {
                    release();
                    return;
                }

                // A recorder that can't start mustn't leave the microphone on.
                try {
                    startRecorder(stream, release);
                } catch {
                    release();
                    failed('audio-capture');
                }
            }, error => failed(microphoneError(error)));
        },
        stop() {
            recognition?.stop();
            recordings.forEach(each => each.stop());
        },
        dispose() {
            letGo(recognition);
            recognition = null;
            recordings.forEach(each => each.throwAway());
        },
    });
}
