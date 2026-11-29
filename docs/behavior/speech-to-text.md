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
- [x] Each phrase heard is handed to the app. `SpeechToTextTests.SpeechToText_ShouldFillTheFieldFromWhatIsSaid_WhenListening`, `TbSpeechToTextTests.SayAsync_ShouldHandThePhraseToTheApp_WhenListening`
- [x] Why it stopped without hearing anything is handed to `OnError`, or announced when the app has none, so a refused microphone isn't silent; a stop that cut recognition short says only "Stopped listening". `TbSpeechToTextTests.Errors_ShouldReachTheApp_WhenRecognitionFails`, `TbSpeechToTextTests.Errors_ShouldBeSaid_WhenTheAppDoesntHandleThem`, `TbSpeechToTextTests.Labels_ShouldWordWhyItStopped_WhenTheAppDoesntHandleErrors`
- [x] In Playwright, `UseFakeSpeechAsync` stands in for the browser's speech recognition and `SayAsync` hands the app a phrase and waits until the app has handled it and, without `Continuous`, until the button stops listening; `SayInterimAsync` hands it words still being recognized, waits until the app has handled them, and throws as `SayAsync` does. As in a browser, one recognition listens at a time, so starting another button stops the first. When the page isn't using fake speech or the button isn't listening, `SayAsync` throws and says what to call. Both work on the package's minimum Playwright version. `SpeechToTextTests.SayAsync_ShouldHandTheAppAPhraseAndWaitForTheStop_WhenThePageUsesFakeSpeech`, `SpeechToTextTests.SayAsync_ShouldKeepListening_WhenTheButtonIsContinuous`, `SpeechToTextTests.SayAsync_ShouldReachOnlyTheButtonStartedLast_WhenAnotherWasListening`, `SpeechToTextTests.SayAsync_ShouldSayWhatToCall_WhenThePageHasNoFakeSpeech`, `HelperFloorTests.Speech_ShouldReachTheApp_WhenSaid`

## Touch

- [x] Tapping does what clicking does, and nothing needs hover. `TbSpeechToText.razor`

## Focus

- [x] The button is named "Dictate", unless `Label` names it, and is pressed while it listens. `TbSpeechToTextTests.Render_ShouldNameTheButtonDictate_WhenGivenNoLabel`, `TbSpeechToTextTests.StartAsync_ShouldListenAndSayItIs_WhenPressed`
- [x] "Listening" and "Stopped listening" are announced, unless `Labels` words them. `TbSpeechToTextTests.StartAsync_ShouldListenAndSayItIs_WhenPressed`, `TbSpeechToTextTests.Labels_ShouldWordTheAnnouncements_WhenGiven`
- [x] Where the browser recognizes no speech, the button stays hidden. `SpeechToTextTests.SpeechToText_ShouldStayHidden_WhenTheBrowserRecognizesNoSpeech`, `TbSpeechToTextTests.Render_ShouldStayHidden_WhenTheScriptHasntFoundSpeechRecognition`
- [x] In forced colors, the button keeps a border, and while it listens it takes the system's highlight, as a pressed button does. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`, `ToggleGroupTests.ToggleGroup_ShouldFillThePressedItemWithTheHighlight_WhenColorsAreForced`
