# Speech to text

Pattern: [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/), a toggle pressed while it listens

Familiar apps: the microphone buttons in Google Docs' voice typing and Gmail's search on phones

## Keyboard

- [x] Enter and Space start listening, and stop it. `SpeechToTextTests.SpeechToText_ShouldFillTheFieldFromWhatIsSaid_WhenListening`

## Pointer

- [x] Pressing it starts listening and pressing it again stops. `TbSpeechToTextTests.StartAsync_ShouldListenAndSayItIs_WhenPressed`
- [x] With `OnInterimText`, the browser reports the words of a phrase heard so far, which the app can show until `OnText` brings the phrase, and listening goes on; a callback set after the first render is the one raised. `TbSpeechToTextTests.SayInterimAsync_ShouldReachTheNewCallback_WhenOnInterimTextIsSetAfterTheFirstRender`, `TbSpeechToTextTests.SayInterimAsync_ShouldHandThePartialWordsToTheAppAndKeepListening_WhenOnInterimTextIsSet`, `SpeechToTextTests.SayInterimAsync_ShouldShowTheWordsSoFar_WhenTheAppHandlesOnInterimText`
- [x] When listening stops before a phrase is finished, `OnInterimText` is raised with an empty string, so the app clears its preview; it isn't raised again after a finished phrase. `TbSpeechToTextTests.StopAsync_ShouldClearThePartialWords_WhenListeningStopsBeforeThePhraseIsFinished`
- [x] After a phrase or an error, the browser stops it: the button unpresses and "Stopped listening" is announced. `SpeechToTextTests.SpeechToText_ShouldFillTheFieldFromWhatIsSaid_WhenListening`, `TbSpeechToTextTests.Stopped_ShouldUnpressTheButtonAndSaySo_WhenTheBrowserStops`, `TbSpeechToTextTests.SayAsync_ShouldEndListeningUnlessContinuous_WhenGivenContinuous`
- [x] Stopping and quickly starting again keeps listening, even when the earlier recognition ends late. `SpeechToTextTests.SpeechToText_ShouldKeepListening_WhenStartedAgainBeforeTheLastStopEnds`, `TbSpeechToTextTests.Stopped_ShouldKeepTheButtonPressed_WhenAnEarlierRecognitionEndsLate`
- [x] Disabling it while it listens stops listening. `TbSpeechToTextTests.Disabled_ShouldStopListening_WhenSetWhileListening`
- [x] With `Recognize`, pressing it records from the microphone and pressing it again stops; the recording goes to `Recognize` with its content type, and the text it returns goes to `OnText`, trimmed. It works where the browser recognizes no speech. `TbSpeechToTextTests.RecordAsync_ShouldHandRecognizeTheRecordingAndOnTextItsText_WhenGivenRecognize`, `SpeechToTextTests.RecordAsync_ShouldPutTheRecognizersTextThroughOnText_WhenTheBrowserRecognizesNoSpeech`
- [x] While `Recognize` runs, the button is busy and takes no press. `TbSpeechToTextTests.RecordAsync_ShouldShowTheButtonBusyAndTakeNoPress_WhenRecognizeIsRunning`
- [x] Recording stops by itself once `MaxRecordingLength` passes: the button unpresses and "Stopped listening" is announced. `SpeechToTextTests.SpeechToText_ShouldStopRecording_WhenMaxRecordingLengthPasses`, `TbSpeechToTextTests.Recorded_ShouldUnpressTheButtonAndSaySo_WhenRecordingReachesItsLimit`
- [x] `Timeout.InfiniteTimeSpan`, or a `MaxRecordingLength` past what a browser's timer can wait (about 24 days), sets no length limit rather than stopping at once. `TbSpeechToTextTests.StartAsync_ShouldRecordWithNoLengthLimit_WhenGivenAnEndlessMaxRecordingLength`
- [x] A recording is recognized once: one for a session that wasn't started as a recording, or was already handed over, is ignored, so a client can't run the recognizer at will. `TbSpeechToTextTests.Recorded_ShouldIgnoreTheRecording_WhenItsSessionWasHandedOverOrNeverRecorded`
- [x] Audio past `MaxRecordingSize` is left out, and .NET refuses a larger recording, which counts as a failure. `SpeechToTextTests.RecordAsync_ShouldLeaveOutAudioPastMaxRecordingSize_WhenGivenMore`, `TbSpeechToTextTests.RecordAsync_ShouldNotReachRecognize_WhenTheRecordingIsLargerThanMaxRecordingSize`
- [x] `Recognize` returning no words raises `OnError` with `NoSpeech`, and throwing raises it with `Other`, or says "Speech recognition failed." without one; either way the button is free again. `TbSpeechToTextTests.RecordAsync_ShouldRaiseOnError_WhenRecognizeFindsNoWordsOrThrows`, `TbSpeechToTextTests.RecordAsync_ShouldSayRecognitionFailedAndFreeTheButton_WhenRecognizeThrows`
- [x] When the button goes away while `Recognize` runs, its token is canceled and nothing more is raised. `TbSpeechToTextTests.DisposeAsync_ShouldCancelRecognize_WhenTheButtonGoesAwayWhileItRuns`
- [x] A `Recognize` set after the first render takes effect once the button stops listening. `TbSpeechToTextTests.Recognize_ShouldTakeEffectOnceTheButtonStops_WhenSetAfterTheFirstRender`
- [x] A refused microphone is announced and unpresses the button, with or without `Recognize`. `SpeechToTextTests.RefuseMicrophoneAsync_ShouldHaveTheButtonSaySo_WhenStarted`
- [x] Each phrase heard is handed to the app. `SpeechToTextTests.SpeechToText_ShouldFillTheFieldFromWhatIsSaid_WhenListening`, `TbSpeechToTextTests.SayAsync_ShouldHandThePhraseToTheApp_WhenListening`
- [x] Why it stopped without hearing anything is handed to `OnError`. When the app has none, it's announced and shown in a tooltip for ten seconds, or until the button starts again or Escape is pressed. A stop that cut recognition short says only "Stopped listening". `TbSpeechToTextTests.Errors_ShouldShowInATooltipUntilDismissed_WhenTheAppDoesntHandleThem`, `SpeechToTextTests.RefuseMicrophoneAsync_ShouldHaveTheButtonSaySo_WhenStarted`, `TbSpeechToTextTests.Errors_ShouldReachTheApp_WhenRecognitionFails`, `TbSpeechToTextTests.Errors_ShouldBeSaid_WhenTheAppDoesntHandleThem`, `TbSpeechToTextTests.Labels_ShouldWordWhyItStopped_WhenTheAppDoesntHandleErrors`
- [x] In Playwright, `UseFakeSpeechAsync` stands in for the browser's speech recognition and `SayAsync` hands the app a phrase and waits until the app has handled it and, without `Continuous`, until the button stops listening; `SayInterimAsync` hands it words still being recognized, waits until the app has handled them, and throws as `SayAsync` does. As in a browser, one recognition listens at a time, so starting another button stops the first. When the page isn't using fake speech or the button isn't listening, `SayAsync` throws and says what to call. Both work on the package's minimum Playwright version. `SpeechToTextTests.SayAsync_ShouldHandTheAppAPhraseAndWaitForTheStop_WhenThePageUsesFakeSpeech`, `SpeechToTextTests.SayAsync_ShouldKeepListening_WhenTheButtonIsContinuous`, `SpeechToTextTests.SayAsync_ShouldReachOnlyTheButtonStartedLast_WhenAnotherWasListening`, `SpeechToTextTests.SayAsync_ShouldSayWhatToCall_WhenThePageHasNoFakeSpeech`, `HelperFloorTests.Speech_ShouldReachTheApp_WhenSaid`
- [x] In both kits, `RecordAsync` hands a button with `Recognize` audio as what it recorded, presses it to stop and waits until the app has handled the text; `SayAsync` and `RecordAsync` each throw for the other kind of button and say which to call. In Playwright, `RefuseMicrophoneAsync` makes the fake microphone refuse. `TbSpeechToTextTests.RecordAsync_ShouldThrow_WhenTheButtonListensThroughTheBrowser`, `TbSpeechToTextTests.SayAsync_ShouldThrow_WhenTheButtonRecordsForRecognize`, `SpeechToTextTests.RecordAsync_ShouldPutTheRecognizersTextThroughOnText_WhenTheBrowserRecognizesNoSpeech`, `SpeechToTextTests.RefuseMicrophoneAsync_ShouldHaveTheButtonSaySo_WhenStarted`

## Touch

- [x] Tapping does what clicking does, and nothing needs hover. `TbSpeechToText.razor`

## Focus

- [x] The button is named "Dictate", unless `Label` names it, and is pressed while it listens. `TbSpeechToTextTests.Render_ShouldNameTheButtonDictate_WhenGivenNoLabel`, `TbSpeechToTextTests.StartAsync_ShouldListenAndSayItIs_WhenPressed`
- [x] "Listening" and "Stopped listening" are announced, unless `Labels` words them, and with `Recognize`, "Recognizing speech" while it runs. `TbSpeechToTextTests.StartAsync_ShouldListenAndSayItIs_WhenPressed`, `TbSpeechToTextTests.Labels_ShouldWordTheAnnouncements_WhenGiven`, `TbSpeechToTextTests.RecordAsync_ShouldHandRecognizeTheRecordingAndOnTextItsText_WhenGivenRecognize`
- [x] Where the browser recognizes no speech, the button stays hidden, and with `Recognize`, where it can't record. `SpeechToTextTests.SpeechToText_ShouldStayHidden_WhenTheBrowserRecognizesNoSpeech`, `SpeechToTextTests.SpeechToText_ShouldHideTheRecordingButton_WhenTheBrowserCantRecord`, `TbSpeechToTextTests.Render_ShouldStayHidden_WhenTheScriptHasntFoundSpeechRecognition`
- [x] In forced colors, the button keeps a border, and while it listens it takes the system's highlight, as a pressed button does. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`, `ToggleGroupTests.ToggleGroup_ShouldFillThePressedItemWithTheHighlight_WhenColorsAreForced`

## Testing helpers

- [x] Playwright's `StopAsync` waits for the button's `data-clicks`, which counts once the app's `OnInterimText` has cleared any partial words. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenACallbackComesApartFromTheChange`

## Telemetry

- [x] With a `TelemetryName`, each `Recognize` call is traced and timed with the action `recognize`, and one that throws counts in `trailblazor.control.failed` and is still said and logged. `TbSpeechToTextTests.RecordAsync_ShouldCountTraceTimeSayAndLogTheFailure_WhenRecognizeThrows`, `TbSpeechToTextTests.RecordAsync_ShouldTimeTheRecognitionAsSucceeded_WhenRecognizeReturnsText`
