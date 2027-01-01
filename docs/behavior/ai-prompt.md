# AI prompt

Pattern: none; a labeled box and buttons, with responses in a list

Familiar apps: the "Ask AI" box in Notion and Google Docs, GitHub Copilot's chat input, Kendo UI's AIPrompt

## Keyboard

- [x] Enter in the box generates, and Shift+Enter starts a new line. `AiPromptTests.Prompt_ShouldGenerateOnEnterAndStartALineOnShiftEnter_WhenTyping`
- [x] Escape stops the response that's generating. `AiPromptTests.Escape_ShouldStopTheResponse_WhenItStreams`
- [x] The Enter that ends an input method's composition doesn't generate. `AiPromptTests.Prompt_ShouldNotGenerate_WhenEnterEndsAComposition`
- [x] Tab moves through the box, the generate button, the suggestions and each response's buttons, in that order. `TbAiPrompt.razor`
- [x] Inline: the button opens the prompt with the focus in its box; Escape or another press on the button closes it and puts the focus back on the button. `AiPromptInlineTests.Open_ShouldShowThePromptUnderTheFieldWithTheFocusInIt_WhenItsButtonIsPressed`, `AiPromptInlineTests.Prompt_ShouldClose_WhenAPressOnItsButtonFocusesAnElementAroundIt`
- [x] Inline: Shift+Tab from the box goes to the button, and a second one moves to the field and closes the prompt; Escape on the button closes it and keeps the focus there. `AiPromptInlineTests.Prompt_ShouldClose_WhenShiftTabMovesTheFocusPastItsButton`, `AiPromptInlineTests.Escape_ShouldCloseThePromptAndKeepTheFocus_WhenPressedOnItsButton`
- [x] Inline: a press in the prompt that lands on no control leaves it open with its keys working, also inside an app shell, whose main area would otherwise take the focus. `AiPromptInlineTests.Prompt_ShouldStayOpenAndKeepItsKeys_WhenAPressInItLandsOnNoControl`
- [x] Inline: Escape stops a suggestion while it streams, keeping the prompt open, and closes it otherwise, leaving the text as it was. `AiPromptInlineTests.Escape_ShouldStopTheSuggestionAndThenClose_WhenPressedTwice`, `TbAiPromptInlineTests.Stop_ShouldEndTheSuggestionAndSaySo_WhenEscapeIsPressedWhileItStreams`

## Pointer

- [x] A suggestion fills the box and puts focus in it, ready to change. `AiPromptTests.Suggestion_ShouldFillTheBoxAndFocusIt_WhenClicked`
- [x] The generate button turns into Stop while a response generates, and back once it ends; Stop works even when the app turns the prompt off meanwhile. `TbAiPromptTests.Prompt_ShouldMarkTheResponseBusyAndOfferStop_WhenItStreams`, `TbAiPromptTests.Stop_ShouldStillWork_WhenThePromptIsTurnedOffMidResponse`
- [x] Copy puts a response's text on the clipboard and says "Copied". `TbAiPromptTests.Copy_ShouldCopyTheTextAndSaySo_WhenPressed`
- [x] Both testing kits' `CopyAsync` return the text copied; in Playwright, `UseFakeBrowserAsync` stands in for the clipboard, so the copy needs no permission. `TbAiPromptTests.Copy_ShouldCopyTheTextAndSaySo_WhenPressed`, `FakeBrowserTests.CopyAsync_ShouldReturnTheResponse_WhenTheAiPromptCopiesIt`
- [x] Retry generates the response again in its place. `TbAiPromptTests.Retry_ShouldGenerateAgainInPlace_WhenPressedOnAnOlderResponse`
- [x] Insert hands the response to the app, and shows only when the app sets `OnInsert`. `TbAiPromptTests.Insert_ShouldRaiseOnInsertWithTheResponse_WhenPressed`
- [x] Inline: the prompt opens under its text field's or markdown editor's box, or under the text selected in a rich text editor, which it follows as the page scrolls. `AiPromptInlineTests.Open_ShouldShowThePromptUnderTheFieldWithTheFocusInIt_WhenItsButtonIsPressed`, `AiPromptInlineTests.Open_ShouldShowThePromptUnderTheSelectedText_WhenInARichTextEditor`
- [x] Inline: `Revise` gets the prompt and the field's text, and the suggestion streams in beside the original, with the removed words in `<del>` and the added ones in `<ins>` once it's done; one suggestion shows at a time. `TbAiPromptInlineTests.Prompt_ShouldStreamTheSuggestionBesideTheOriginalAndMarkTheChangedWords_WhenGenerated`, `TbAiPromptInlineTests.Prompt_ShouldShowOneSuggestionAtATime_WhenPromptedAgain`, `WordChangesTests.Between_ShouldMarkOnlyTheWordsThatChanged_WhenGivenARewrite`
- [x] Inline: Accept puts the suggestion in place of the text and closes; Reject leaves the text and closes. In a rich text editor, Accept is one step to undo; in a markdown editor, it replaces all the markdown. `TbAiPromptInlineTests.Accept_ShouldPutTheSuggestionInTheFieldAndClose_WhenPressed`, `TbAiPromptInlineTests.Reject_ShouldLeaveTheFieldsTextAndClose_WhenPressed`, `AiPromptInlineTests.Accept_ShouldReplaceTheSelectionAsOneStepToUndo_WhenInARichTextEditor`, `TbAiPromptInlineTests.Accept_ShouldReplaceTheWholeMarkdown_WhenThePromptIsInAMarkdownEditor`
- [x] Inline: a press outside the prompt closes it and stops a suggestion still streaming. `AiPromptInlineTests.Prompt_ShouldClose_WhenPressedOutside`, `TbAiPromptInlineTests.Close_ShouldStopTheSuggestionAndCloseThePrompt_WhenTheScriptClosesIt`
- [x] Inline: a quick action fills the box, and the prompt opens again with an empty box and no suggestion. `TbAiPromptInlineTests.Suggestion_ShouldFillTheBox_WhenAQuickActionIsChosen`, `TbAiPromptInlineTests.Open_ShouldStartWithAnEmptyBoxAndNoSuggestion_WhenOpenedAgain`
- [x] Both testing kits open an inline prompt, prompt it, and accept or reject its suggestion. `AiPromptInlineTests.Helper_ShouldOpenPromptAcceptAndReject_WhenUsedOnATextField`, `TbAiPromptInlineTests.Telemetry_ShouldCountOpenGenerateAcceptAndReject_WhenItHasATelemetryName`

## Touch

- [x] The same buttons work by tap; nothing needs hover or a long press. `TbAiPrompt.razor`

## Focus

- [x] Focus on the generate button stays put when it turns into Stop and back. `AiPromptTests.Generate_ShouldKeepFocus_WhenItTurnsIntoStopAndBack`
- [x] A response's start, end, stop or failure is read out, not each chunk, and the response is busy while it streams. `TbAiPromptTests.Prompt_ShouldStreamTheResponseAndSayWhenItIsReady_WhenGenerated`, `TbAiPromptTests.Prompt_ShouldMarkTheResponseBusyAndOfferStop_WhenItStreams`
- [x] A failed response says so and offers Retry, and the app's template gets the error. `TbAiPromptTests.Prompt_ShouldMarkTheResponseFailedAndKeepTheError_WhenGenerateThrows`
- [x] `FocusAsync` moves focus to the box, and opens an inline prompt first. `TbAiPromptInlineTests.FocusAsync_ShouldOpenThePromptThenFocusItsBox_WhenItIsInline`
- [x] Inline: a suggestion's start, end, stop or failure is read out as a response's is, and a failed one with no text offers no Accept. `TbAiPromptInlineTests.Prompt_ShouldStreamTheSuggestionBesideTheOriginalAndMarkTheChangedWords_WhenGenerated`, `TbAiPromptInlineTests.Prompt_ShouldSaySoAndOfferNoAccept_WhenReviseThrowsBeforeAnyText`, `TbAiPromptInlineTests.Stop_ShouldEndTheSuggestionAndSaySo_WhenEscapeIsPressedWhileItStreams`
- [x] In forced colors, the prompt box and each response keep their borders. `ForcedColorsTests.Example_ShouldKeepEachPartsBorders_WhenColorsAreForced`, `AiPromptTests.Response_ShouldKeepItsBorder_WhenColorsAreForced`
- [x] In forced colors, an inline prompt keeps its border, and the words its suggestion removes stay struck through and the ones it adds underlined. `AiPromptInlineTests.Prompt_ShouldKeepItsBorderAndItsMarkedWords_WhenColorsAreForced`
- [x] Its page says what it counts with a `TelemetryName`: shown, and each `generate`, `choose_suggestion`, `retry`, `stop`, `copy` and `insert`, and an inline prompt's `open`, `accept` and `reject`. `ExampleCatalogTests.Example_ShouldDocumentTelemetry_WhenAComponentCountsUses`, `TbAiPromptInlineTests.Telemetry_ShouldCountOpenGenerateAcceptAndReject_WhenItHasATelemetryName`
- [x] With a `TelemetryName`, a `Generate` that throws is counted in `trailblazor.control.failed` with the action `generate`, traced and timed; one that finishes is timed, and one the user stops isn't. `TbAiPromptTests.Telemetry_ShouldCountTraceAndTimeTheFailure_WhenGenerateThrows`, `TbAiPromptTests.Telemetry_ShouldTimeTheResponseAndCountNoFailure_WhenItIsReady`, `TbAiPromptTests.Telemetry_ShouldNotTimeTheResponse_WhenTheUserStopsIt`

## Not applicable

- A conversation's history and its feed keys: that's a chat, a different control.
- Rendering Markdown: the app's `OutputTemplate` draws a response however it likes.
