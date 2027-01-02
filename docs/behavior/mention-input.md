# Mention input

Pattern: [Combobox](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/), on a text field that keeps focus

Familiar apps: mentioning someone with @ in GitHub, Slack or Google Docs comments

## Keyboard

- [x] A trigger at the start of a word opens suggestions under it as the text after it is typed; a trigger inside a word doesn't. `MentionInputTests.MentionInput_ShouldSuggestUnderTheTrigger_WhenItStartsAWord`
- [x] Down and Up move through the suggestions and wrap, with `aria-activedescendant` on the field. `MentionInputTests.MentionInput_ShouldChooseWithTheKeys_WhenSuggestionsShow`
- [x] Enter or Tab puts the active suggestion in, with a space after it. `MentionInputTests.MentionInput_ShouldChooseWithTheKeys_WhenSuggestionsShow`
- [x] Holding Enter puts a suggestion in once, and doesn't go on to start new lines or, in a one-line input, submit the form. Holding Tab doesn't go on to leave the field. `ChoiceHeldEnterTests.MentionInput_ShouldChooseOnceAndKeepFocus_WhenTheKeyIsHeld`, `mention-suggestions.js`
- [x] After Escape, a later search that is slow opens the list to say "Searching…", not with the suggestions from before. `MentionSearchTests.MentionInput_ShouldNotShowEarlierSuggestions_WhenALaterSearchIsSlow`
- [x] Moving the caret out of the mention closes the suggestions. `MentionInputTests.MentionInput_ShouldStopSuggesting_WhenTheCaretLeavesTheMention`
- [x] Escape closes the suggestions until the text changes. `MentionInputTests.MentionInput_ShouldStayClosedUntilTheTextChanges_WhenEscapeIsPressed`
- [x] A choice from suggestions that newer typing replaced isn't counted. `TbMentionInputTests.OnChosen_ShouldNotCountTheChoice_WhenItComesFromSuggestionsALaterQueryReplaced`
- [x] Enter or Tab pressed while suggestions show and newer ones are on their way puts the first of the newer ones in once they arrive. `MentionInputTests.MentionInput_ShouldChooseTheFirstOfTheLatestSuggestions_WhenEnterOrTabIsPressedBeforeTheyArrive`
- [x] That waiting choice is dropped when the newer suggestions come back empty, when some of the mention being typed is deleted or the caret moves back into it before they arrive, or when the focus leaves the field. `MentionInputTests.MentionInput_ShouldDropTheWaitingChoice_WhenNothingMatchesTextIsDeletedOrTheFocusLeaves`
- [x] Text typed after Enter or Tab, before the newer suggestions arrive, doesn't drop the choice: keys count in the order pressed, so the suggestion goes in before that text and the caret stays after the text. The space after the suggestion stands in for a space typed first. The list closes when that text is typed, so the keys pressed next aren't taken for its own. `MentionInputTests.MentionInput_ShouldPutTheChoiceInBeforeWhatIsTypedNext_WhenTextFollowsTheKeyBeforeTheyArrive`
- [x] `Search` runs once typing has paused for `DebounceDelay`, 200 milliseconds unless set, so a name typed quickly searches once. Suggestions from `Items` don't wait. `MentionSearchTests.MentionInput_ShouldSearchOnce_WhenANameIsTypedQuickly`, `TbMentionInputTests.Render_ShouldGiveTheScriptTheDelayOnlyWithASearch_WhenCalled`
- [x] Enter or Tab pressed while suggestions show and before the pause is over searches at once, and puts in the first suggestion that comes. `MentionSearchTests.MentionInput_ShouldSearchAtOnce_WhenEnterIsPressedBeforeTypingPauses`
- [x] While the list shows only a message, Enter starts a line as usual, and Escape closes the list. `MentionSearchTests.MentionInput_ShouldOpenToSayItSearchesAndThatItFailed_WhenTheSearchIsSlowOrFails`, `mention-suggestions.js`
- [x] Nothing is suggested until `MinCharacters` have been typed after the trigger. `TbMentionInputTests.TypeAsync_ShouldSuggestNothing_WhenTheTextIsShorterThanMinCharacters`
- [x] Typing and pasting stop at `MaxLength`. A mention that would go past it with the space after it isn't put in, and screen readers hear how many characters are left. `MentionSearchTests.MentionInput_ShouldLeaveOutAMentionThatDoesNotFit_WhenItHasAMaxLength`
- [x] Undo takes a mention out again. `MentionInputTests.MentionInput_ShouldTakeTheMentionOut_WhenUndone`

## Pointer

- [x] A click on a suggestion puts it in, and focus stays in the field. `MentionInputTests.Helper_ShouldTypeAndChooseAMention_WhenFoundByLabel`
- [x] Moving the pointer over a suggestion makes it the active one, and a pointer that rests over the list leaves the active suggestion to the keys when the list scrolls under it: a move that the browser sends for the scroll, with the pointer where it was, is left alone, such as the one WebKit sends a moment after a scroll. `RestingPointerTests.MentionInput_ShouldLeaveTheActiveOptionToTheKeys_WhenItsListScrollsUnderARestingPointer`
- [x] The pointer's place is kept for each window and each kind of pointer, so a pointer that rests over the list is still known to rest after a move elsewhere: by a finger while the mouse rests, or in another of the app's windows where each window has a pointer of its own, as in a test browser. The lists share the script that keeps it. `resting-pointer.js`, `RestingPointerTests.Autocomplete_ShouldLeaveTheActiveOptionToTheKeys_WhenAnotherPointerMovedInAnotherWindowSince`

## Touch

- [x] Tapping a suggestion does what clicking does, and nothing needs hover. `TbMentionInput.razor`
- [x] In a short window, as at 400% zoom, the suggestions open above the caret when there's more room there, and shrink to the room on that side and scroll. The list shares the select's list styles, which the test covers through the select and the time picker. `CrampedListTests.List_ShouldFitTheRoomierSideAndScrollToItsLastOption_WhenNeitherSideHasRoomForAll`

## Focus

- [x] With `Lines="1"`, the input is a combobox whose `aria-expanded` follows the list; a text area stays a text box. `TbMentionInputTests.Render_ShouldMakeAOneLineFieldACombobox_WhenLinesIsOne`
- [x] A search that fails is logged as a warning with its exception, and counted in `trailblazor.control.failed` when the field has a `TelemetryName`. `LoadFailureTests.MentionInput_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows`
- [x] With a `TelemetryName`, each `Search` call records how long it took in `trailblazor.load.duration`, with the action `search`. `LoadDurationTests.MentionInput_ShouldRecordHowLongItsSearchTook_WhenTheUserTypesATrigger`
- [x] When the search fails, the list opens or stays open to say "Couldn't load suggestions.", which screen readers hear, and the app hears the exception. `TbMentionInputTests.TypeAsync_ShouldShowAndReportTheFailure_WhenTheSearchFails`, `MentionSearchTests.MentionInput_ShouldOpenToSayItSearchesAndThatItFailed_WhenTheSearchIsSlowOrFails`
- [x] When the search is still running after half a second, screen readers hear "Searching…", and the list opens to say so or keeps the suggestions it already shows. `TbMentionInputTests.Search_ShouldShowAndSayThatItRuns_WhenItTakesLongerThanHalfASecond`, `MentionSearchTests.MentionInput_ShouldOpenToSayItSearchesAndThatItFailed_WhenTheSearchIsSlowOrFails`
- [x] With `ShowCount`, the count under the field follows each keystroke and describes the field, with the limit when it has a `MaxLength`. Screen readers hear the characters left as they reach 20 and 0. `TbMentionInputTests.Render_ShouldLimitCountAndGrowTheField_WhenGivenMaxLengthShowCountAndMaxLines`, `TbMentionInputTests.CharactersLeft_ShouldBeSaidInTheLabelsWords_WhenTheScriptReportsThem`, `MentionSearchTests.TextArea_ShouldCountTypingAndGrowUpToMaxLinesThenScroll_WhenGivenShowCountAndMaxLines`
- [x] A value set from code that is longer than `MaxLength` shows an error and blocks the form. `TbMentionInputTests.Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength`
- [x] A line break counts as one character toward the count and `MaxLength`, also in a value that holds it as two, as a static form posts it. `TbMentionInputTests.Submit_ShouldCountALineBreakAsOneCharacter_WhenTheValueWritesItAsTwo`
- [x] With `MaxLines`, the text area grows with its text up to that many lines, then scrolls. `MentionSearchTests.TextArea_ShouldCountTypingAndGrowUpToMaxLinesThenScroll_WhenGivenShowCountAndMaxLines`
- [x] The text area's scrollbar and resize handle are at the box's edge, unless something is in the `End` slot, as a text field's are. `trailblazor.css`
- [x] The field is named by its label, and so is the list of suggestions. `TbMentionInputTests.Render_ShouldBeALabeledFieldThatControlsAListOfSuggestions_WhenCalled`
- [x] Each suggestion is named by its text and described by its description. `TbMentionInputTests.TypeAsync_ShouldSuggestTheItemsMatchingTheTextAfterTheTrigger_WhenATriggerStartsAWord`
- [x] The app hears each mention's item while its text stays, and loses it when the text goes. `TbMentionInputTests.ChooseAsync_ShouldPutTheMentionInAndReportIt_WhenASuggestionIsChosen`, `TbMentionInputTests.TypeAsync_ShouldDropAMention_WhenItsTextIsDeleted`
- [x] In forced colors, the suggestions have a border on every side, and the active one keeps its outline. `MentionInputTests.Suggestions_ShouldKeepTheirBorderAndTheActiveOutline_WhenColorsAreForced`
- [x] The list fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`
- [x] `Start` and `End` show the app's content before and after the text, in the box's `start` and `end` slots. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`

## Testing helpers

- [x] `ChooseAsync` finds a suggestion that an `ItemTemplate` draws by its item's text, which `data-text` holds, when no option has that whole name. `TemplatedOptionTests.MentionInput_ShouldChooseASuggestionByItsText_WhenATemplateDrawsIt`, `TemplatedOptionsTests.ChooseAsync_ShouldChooseAnOptionByItsItemsText_WhenATemplateOrColumnsDrawIt`
- [x] The input counts each change of its text in `data-text-commits` once the app's `ValueChanged` and `MentionsChanged` have finished, and Playwright's `TypeAsync` and `ChooseAsync` wait for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAnEditorBuilderTourLightboxOrMentionIsSlow`

## Telemetry

- [x] With a `TelemetryName`, typed text, mentions chosen included, counts one `change` when focus leaves the field, not one for each key. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, `FieldTelemetryTests.MentionInput_ShouldCountTheTypingOnce_WhenTheUserLeavesIt`

## Not applicable

- Telling a browser's own move from the user's before the pointer has really moved in the window: the library learns the pointer's place from its real moves, so the first move a kind of pointer makes in a window counts as the user's, whoever sent it. The move's own `movementX` and `movementY` don't help: the test browsers report zero for real moves too.
- Mentions in formatted text: the rich text editor suggests and keeps them itself, with `MentionTriggers`.
