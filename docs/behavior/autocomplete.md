# Autocomplete

Pattern: [Editable combobox with list autocomplete](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/examples/combobox-autocomplete-list/)

Familiar apps: a browser's address bar, the search boxes in Google and GitHub

## Keyboard

- [x] Typing opens the list and searches. `AutocompleteTests.Autocomplete_ShouldSearchAndChooseWithTheKeys_WhenTheUserTypes`
- [x] `MaxLength` limits the typed text and `ShowCount` counts it, describing the input, and the characters left are read out near the limit. `TbAutocompleteTests.Render_ShouldLimitAndCountTheTypedText_WhenGivenAMaxLengthAndShowCount`, `TbAutocompleteTests.CharactersLeft_ShouldBeSaidInTheLabelsWords_WhenTheScriptReportsAThreshold`, `TbAutocompleteTests.Submit_ShouldBlockTheFormAndExplain_WhenAValueSetFromCodeIsLongerThanMaxLength`, `AutocompleteTests.Autocomplete_ShouldCountAsTheUserTypes_WhenGivenShowCount`
- [x] With `FreeText`, Down and Up reach the typed text's option, and Enter takes the text, keeping focus in the input. `AutocompleteTests.Autocomplete_ShouldTakeTheTypedText_WhenItsOwnOptionIsChosenWithTheKeys`; chosen while newer typing waits to be searched, it takes and shows the text it names. `AutocompleteTests.Autocomplete_ShouldShowTheTextItTook_WhenTheTypedTextsOptionIsChosenDuringTheWait`
- [x] With a `Search`, quick typing searches once, for the text typed before the pause, since the browser waits out `DebounceDelay`. `AutocompleteTests.Autocomplete_ShouldSearchOnceForTheTextTypedBeforeAPause_WhenGivenASearch`
- [x] Enter during that wait still commits everything typed before it, and the list stays closed. `AutocompleteTests.Autocomplete_ShouldTakeTheTextTypedJustBefore_WhenEnterIsPressedDuringTheWait`
- [x] Escape during that wait still searches the typed text, and the list stays closed. `AutocompleteTests.Autocomplete_ShouldStayClosedAndSearchTheTypedText_WhenEscapeIsPressedDuringTheWait`
- [x] Choosing a suggestion during that wait drops the waiting text instead of searching it. `AutocompleteTests.Autocomplete_ShouldChooseWithoutSearchingTheWaitingText_WhenASuggestionIsChosenDuringTheWait`
- [x] Down and Up move through an open list, and wrap at its ends. `autocomplete.js`
- [x] Down and Up skip a suggestion that `ItemDisabled` marks. A click doesn't choose it either, nor, without `FreeText`, does typing its text, and screen readers hear it as unavailable. `AutocompleteTests.Autocomplete_ShouldSkipADisabledSuggestion_WhenTheArrowKeysMove`, `TbAutocompleteTests.ItemDisabled_ShouldMarkTheSuggestionAndKeepItFromBeingChosen_WhenItIsDisabled`
- [x] Down and Up stop on a disabled suggestion that has an `ItemDisabledReason`, and Enter there chooses nothing. The reason shows under the suggestion and describes it, without being part of its name. `ItemAttributes` adds attributes to a suggestion. `OptionReasonTests.Autocomplete_ShouldStopOnASuggestionThatSaysWhyItIsOffAndNotChooseIt_WhenTheKeysReachIt`, `TbAutocompleteTests.ItemDisabledReason_ShouldDescribeTheSuggestionWithoutNamingIt_WhenItIsDisabled`
- [x] Alt+Down opens the list without moving to an option. `autocomplete.js`
- [x] Enter chooses the active option, closes the list and stays in the field. `AutocompleteTests.Autocomplete_ShouldSearchAndChooseWithTheKeys_WhenTheUserTypes`
- [x] Holding Enter chooses the active option once and doesn't go on to submit the form. `ChoiceHeldEnterTests.Autocomplete_ShouldChooseWithoutSubmittingItsForm_WhenEnterIsHeld`
- [x] Enter with no active option closes the list and settles the typed text: a matching option is chosen, `FreeText` keeps it, and anything else goes back to the chosen value. `AutocompleteTests.Autocomplete_ShouldTakeTypedTextAsTheValue_WhenFreeTextIsEnteredOrLeft`
- [x] Escape closes an open list and keeps the text. `AutocompleteTests.Autocomplete_ShouldCloseAndPutBackTheChosenText_WhenEscapeIsPressedAndTheFieldIsLeft`
- [x] Escape on a closed list is left for what surrounds it, such as a dialog. `autocomplete.js`
- [x] Arrows pass over the status message. `AutocompleteTests.Listbox_ShouldStayOpenWithNothingActive_WhenItsMessageIsClickedOrArrowedTo`
- [x] Tab closes the list and settles the typed text the same way. `AutocompleteTests.Autocomplete_ShouldTakeTypedTextAsTheValue_WhenFreeTextIsEnteredOrLeft`
- [x] With a control in `Header` or `Footer`, Tab from the input moves to it and leaves the list open, and the typed text stays as it is until focus leaves the field, which then settles it as Tab does. Shift+Tab goes back to the input. `ListExtrasTests.Autocomplete_ShouldKeepTheTypedTextUntilFocusLeaves_WhenTabMovesToItsFooter`
- [x] Enter and Escape go to an input method while it composes text, not to the list. `AutocompleteTests.Autocomplete_ShouldLeaveTheKeyToTheIme_WhenItIsComposing`
- [x] With `Items`, the suggestions are the items whose text contains what's typed, ignoring case and accents. `TbAutocompleteTests.Input_ShouldSuggestTheMatchingItems_WhenTheUserTypes`, `TbAutocompleteTests.Input_ShouldIgnoreAccents_WhenTheItemsAreLocal`
- [x] `ItemKeywords` finds an item by other words too, after the items found by their text. Text committed on leaving the field still has to be an item's own. `TbAutocompleteTests.ItemKeywords_ShouldFindItemsAfterThoseWhoseTextMatches_WhenTheTypedTextIsInAKeyword`, `TbAutocompleteTests.ItemKeywords_ShouldNotCommitAnItem_WhenAKeywordIsTypedAndTheFieldLeft`
- [x] With `FreeText` and `UpdateOnInput`, the value follows what's typed, without changing the text or offering it as an option, and leaving the field still chooses a suggestion the text matches, or else shows the value's own text. Typing the chosen value's text back brings that value back. It updates after the pause in typing that a `Search` waits for. `TbAutocompleteTests.Input_ShouldUpdateTheValueAndLeaveTheTextAlone_WhenUpdateOnInput`, `TbAutocompleteTests.Input_ShouldKeepTheTextAsTyped_WhenUpdateOnInputAndTheAppTakesAnEarlierValueLate`, `TbAutocompleteTests.Change_ShouldChooseTheSuggestionTheTextMatches_WhenUpdateOnInputTookTheTextItself`, `TbAutocompleteTests.Change_ShouldShowTheValuesOwnText_WhenUpdateOnInputTookTheValueAlready`, `TbAutocompleteTests.Input_ShouldBringTheChosenValueBack_WhenUpdateOnInputAndItsTextIsTypedBack`, `FieldTelemetryTests.Autocomplete_ShouldCountOneChangeForEachEdit_WhenUpdateOnInput`
- [x] `ItemGroup` lists each group's matches together under its name, in the order the groups first appear, as a `group` named by its heading. `TbAutocompleteTests.ItemGroup_ShouldListEachGroupsSuggestionsTogetherUnderItsName_WhenGiven`

## Pointer

- [x] With `FreeText`, when typed text reads as a new value and committing it wouldn't take a suggestion that can be chosen, the list offers it as an option, "Use" and the text, and choosing it takes the text. A search that finds nothing reads it out after "No matches"; with `Items`, typing on while nothing matches says it only once. `TbAutocompleteTests.FreeText_ShouldOfferTheTypedTextAndSayIt_WhenNothingMatches`, `TbAutocompleteTests.FreeText_ShouldOfferTheTypedText_WhenOnlyADisabledSuggestionOrNoneHasIt`, `TbAutocompleteTests.FreeText_ShouldOfferNoTypedTextOption_WhenCommittingItWouldTakeASuggestionOrKeepTheValue`, `TbAutocompleteTests.FreeText_ShouldOfferNoTypedTextOption_WhenTheTextIsntAValue`, `TbAutocompleteTests.Input_ShouldSayNoMatchesOnce_WhenEachKeyOfFreeTextFindsNothing`, `TbAutocompleteTests.Render_ShouldOfferNoTypedTextOption_WhenNotFreeText`
- [x] `HideFreeTextOption` leaves that option out, and Enter or leaving the field still takes the text. `TbAutocompleteTests.FreeText_ShouldTakeTheTypedTextWithoutOfferingIt_WhenItsOptionIsHiddenOrTheValueFollowsTyping`
- [x] With a `Comparer`, such as one matching entities by id, a value loaded again still marks its suggestion as chosen, and choosing that suggestion again leaves the form clean. A value loaded again with new text puts that text in the field. `ComparerTests.Autocomplete_ShouldMarkTheReloadedValuesSuggestion_WhenGivenAComparer`, `ComparerTests.Autocomplete_ShouldLeaveTheFormClean_WhenTheReloadedValuesSuggestionIsChosenAgain`, `ComparerTests.Autocomplete_ShouldShowTheNewText_WhenTheParentPassesTheValueAgainRenamed`
- [x] Clicking anywhere in the box outside its controls, such as its padding, focuses the input, also when something around the field can take the focus itself, such as a tab's or a dock's panel. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsPressed`, `FieldBoxTests.Box_ShouldFocusItsInput_WhenSomethingAroundTheFieldCanTakeTheFocusToo`
- [x] A press on the box's padding leaves an open list open. `FieldBoxTests.Box_ShouldLeaveAnOpenListOpen_WhenItsPaddingIsPressed`
- [x] A press on a control inside the box closes an open list when focus was in the input. A list opened from code, with focus elsewhere, stays open until a click outside the box or Escape. `FieldBoxTests.Box_ShouldCloseAnOpenList_WhenItsClearButtonIsPressedWithFocusInTheInput`
- [x] Clicking a suggestion chooses it and keeps focus in the field. `AutocompleteTests.Autocomplete_ShouldKeepFocusInTheInput_WhenAnOptionIsClicked`
- [x] Hovering a suggestion makes it the active one. `autocomplete.js`
- [x] A pointer that rests over the list leaves the active suggestion to the keys when the list scrolls under it: a move that the browser sends for the scroll, with the pointer where it was, is left alone, such as the one WebKit sends a moment after a scroll. `RestingPointerTests.Autocomplete_ShouldLeaveTheActiveOptionToTheKeys_WhenItsListScrollsUnderARestingPointer`
- [x] The pointer's place is kept for each window and each kind of pointer, so a pointer that rests over the list is still known to rest after a move elsewhere: by a finger while the mouse rests, or in another of the app's windows where each window has a pointer of its own, as in a test browser. The lists share the script that keeps it. `resting-pointer.js`, `RestingPointerTests.Autocomplete_ShouldLeaveTheActiveOptionToTheKeys_WhenAnotherPointerMovedInAnotherWindowSince`
- [x] Clicking the status message does nothing and leaves the list open. `AutocompleteTests.Listbox_ShouldStayOpenWithNothingActive_WhenItsMessageIsClickedOrArrowedTo`
- [x] `Header` and `Footer` sit in a popup with the list, above and below it and outside it, and without them the list is the popup; the script attaches again when they come or go. A press on them keeps focus in the input. `TbAutocompleteTests.Render_ShouldPutTheHeaderAndFooterInThePopupOutsideTheListbox_WhenGivenThem`, `TbAutocompleteTests.Render_ShouldKeepTheListboxAsThePopup_WhenThereIsNoHeaderOrFooter`, `TbAutocompleteTests.Footer_ShouldAttachTheScriptAgainToTheNewList_WhenItComesOrGoes`
- [x] `Header` and `Footer` are drawn again after each search, so they can show what it found, and one left empty takes no room. `TbAutocompleteTests.Footer_ShouldShowWhatTheSearchFound_WhenNothingElseRendersIt`, `ListExtrasTests.Autocomplete_ShouldHideItsFooter_WhenItIsEmpty`
- [x] Clicking elsewhere closes the list once the click's own handlers have run. A right-click, a middle-click or a press on a disabled control elsewhere fires no click event, so the list closes when focus leaves the field instead, and a press that turns into a drag or a scroll closes it as soon as the press is canceled, if focus has left. `autocomplete.js`, `AutocompleteTests.Listbox_ShouldStillCloseOnTab_WhenAMiddleClickElsewhereCameFirst`, `AutocompleteTests.Listbox_ShouldStillCloseOnTab_WhenADisabledButtonElsewhereWasPressed`, `AutocompleteTests.Listbox_ShouldClose_WhenAPressElsewhereTurnsIntoADrag`
- [x] A list opened from code closes on a click elsewhere or Escape, even if focus never reached the field. `AutocompleteTests.Listbox_ShouldClose_WhenOpenedFromCodeAndClickedElsewhere`, `AutocompleteTests.Listbox_ShouldClose_WhenOpenedFromCodeAndEscapeIsPressed`
- [x] A drag that starts in the field and ends outside it leaves the list open. `AutocompleteTests.Listbox_ShouldStayOpen_WhenADragFromTheFieldEndsOutsideIt`
- [x] While focus is elsewhere, a button that toggles a list opened from code closes it, and doesn't reopen it. `AutocompleteTests.Listbox_ShouldStayClosed_WhenAButtonElsewhereTogglesItShut`
- [x] With focus in the field, a button that toggles the list closes it, and doesn't reopen it. `AutocompleteTests.Listbox_ShouldStayClosed_WhenAButtonTogglesItShutWithFocusInTheField`
- [x] A press that opens the list isn't taken for a click elsewhere when it's released. `AutocompleteTests.Listbox_ShouldStayOpen_WhenAPressThatOpensItIsReleasedAfterAnEarlierClickElsewhere`
- [x] A button elsewhere activated from the keyboard leaves the list open, and Escape closes it. `autocomplete.js`

## Touch

- [x] A tap on the box's padding focuses the input. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsTapped`
- [x] A tap on a suggestion chooses it through the same pointer and click handlers. `autocomplete.js`
- [x] In a short window, as at 400% zoom, the list opens above the box when there's more room there, and shrinks to the room on that side and scrolls. The test uses the time picker, whose list is an autocomplete's. `CrampedListTests.List_ShouldFitTheRoomierSideAndScrollToItsLastOption_WhenNeitherSideHasRoomForAll`

## Focus

- [x] A search that fails is logged as a warning with its exception, and counted in `trailblazor.control.failed` when the field has a `TelemetryName`. One that fails after the user typed again is neither logged nor counted. `LoadFailureTests.Autocomplete_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows`, `LoadFailureTests.Autocomplete_ShouldLogAndCountNothing_WhenAnEarlierSearchFailsAfterTheUserTypedAgain`
- [x] With a `TelemetryName`, each `Search` call runs in a `TbAutocomplete search` span from the `Trailblazor` source, with the number of results kept, and a search the user moved on from ends `canceled`. `TelemetrySpanTests.Autocomplete_ShouldTraceItsSearch_WhenSomeoneListens`, `TelemetrySpanTests.Autocomplete_ShouldEndASearchTheUserMovedOnFromAsCanceled_WhenTheyTypeAgain`
- [x] With a `TelemetryName`, each `Search` call also records how long it took in `trailblazor.load.duration`, with the action `search`; a search the user moved on from isn't recorded. `LoadDurationTests.Autocomplete_ShouldRecordHowLongItsSearchTook_WhenTheUserTypes`, `LoadDurationTests.Autocomplete_ShouldRecordOnlyTheLastSearch_WhenTheUserTypesAgainWhileOneRuns`
- [x] Focus stays in the field while the list is open, and `aria-activedescendant` names the active option. `AutocompleteTests.Autocomplete_ShouldSearchAndChooseWithTheKeys_WhenTheUserTypes`
- [x] Typing again clears the active option. `autocomplete.js`
- [x] Leaving the field puts back the chosen value's text, unless it's `FreeText`. `AutocompleteTests.Autocomplete_ShouldCloseAndPutBackTheChosenText_WhenEscapeIsPressedAndTheFieldIsLeft`
- [x] With `Columns`, the active suggestion is named by each column's title and value, so the titles are heard with each suggestion. `TbAutocompleteColumnsTests.Columns_ShouldNameEachSuggestionByItsTitlesAndValues_WhenGiven`
- [x] With `Columns`, the titles stay in view as the list scrolls, without covering the active suggestion. `AutocompleteColumnsTests.Columns_ShouldKeepTheActiveSuggestionClearOfTheTitles_WhenTheListWrapsToTheTop`
- [x] Clearing moves focus to the field. `TbAutocompleteTests.Click_ShouldClearTheFieldAndFocusIt_WhenTheClearButtonIsClicked`
- [x] A disabled or read-only field doesn't open the list. `autocomplete.js`
- [x] With `OpenOnFocus`, focus coming into the field opens the list with suggestions for its text. `AutocompleteTests.OpenOnFocus_ShouldShowTheSuggestions_WhenTheFieldGetsFocus`
- [x] With `OpenOnFocus`, focus coming back from within the field, such as after a choice or a clear, doesn't open the list again. `AutocompleteTests.OpenOnFocus_ShouldLeaveTheListClosed_WhenFocusComesBackFromWithinTheField`, `AutocompleteTests.OpenOnFocus_ShouldLeaveTheListClosed_WhenFocusTabsBackFromTheClearButton`
- [x] A read-only field can't take a suggestion left over from before it became read-only. `AutocompleteTests.Autocomplete_ShouldNotActivateAnOption_WhenAnArrowIsPressedAfterTheFieldTurnedReadOnly`, `TbAutocompleteTests.Click_ShouldLeaveTheValue_WhenTheFieldTurnedReadOnlyOrDisabledWithTheListShowing`
- [x] Text typed before the field turned read-only isn't committed, and the value's text comes back. `TbAutocompleteTests.Change_ShouldPutBackTheValuesText_WhenTheFieldTurnedReadOnlyWithTextTyped`
- [x] `Start` and `End` content sit in the box before and after the input, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] In forced colors, the open list has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the active option keeps its outline. `AutocompleteTests.ActiveOption_ShouldKeepItsOutline_WhenColorsAreForced`
- [x] A search still running after half a second says "Searching…" once, politely; a faster one stays quiet. `TbAutocompleteTests.Search_ShouldSaySearchingOnce_WhenItTakesLongerThanHalfASecond`, `TbAutocompleteTests.Search_ShouldStayQuietAboutSearching_WhenItFinishesWithinHalfASecond`
- [x] The list fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`
- [x] The message shown in place of suggestions, such as "Type to search" or "No matches", describes the list instead of being an option, so screen readers don't hear a disabled option and a test counting options gets none. `TbAutocompleteTests.Render_ShouldDescribeTheListByTheMessageInsteadOfAnOption_WhenOnlyAMessageShows`
- [x] With no helper text, message or count, the input has no `aria-describedby`, rather than an empty one, on a static page too. `ComponentContractTests.Render_ShouldLeaveAriaDescribedByOff_WhenNothingDescribesAnElement`

## Testing helpers

- [x] `ChooseAsync` finds a suggestion that an `ItemTemplate` or `Columns` draws by its item's text, which `data-text` holds, when no option has that whole name. `TemplatedOptionTests.Autocomplete_ShouldChooseASuggestionByItsItemText_WhenATemplateDrawsIt`, `TemplatedOptionsTests.ChooseAsync_ShouldChooseAnOptionByItsItemsText_WhenATemplateOrColumnsDrawIt`
- [x] Both kits read a suggestion's name as the browser does when its parts have no space between them, such as two chips, and `ChooseAsync` takes that name. `PartLayoutTests.Autocomplete_ShouldReadASpaceBetweenAnOptionsChips_WhenTheMarkupHasNone`, `BoxedNamesTests.Autocomplete_ShouldChooseASuggestionByTheNameItReads_WhenItsChipsHaveNoSpaceBetween`
- [x] `ChooseAsync` chooses a `FreeText` field's typed text by its option's name, in bUnit and Playwright, and `Suggestions` and `SuggestionsAsync()` leave that option out. `TbAutocompleteTests.ChooseAsync_ShouldTakeTheTypedText_WhenGivenItsOwnOptionsName`, `AutocompleteTests.ChooseAsync_ShouldTakeTheTypedText_WhenGivenItsOwnOptionsName`
- [x] The list counts each open and close its script reports in `data-open-sent`, and each one whose `OpenChanged` has finished in `data-open-commits`; Playwright's `TypeAsync`, `ChooseAsync`, `EnterAsync` and `ClearAsync` wait until the two match. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. Typing searches without counting; choosing a suggestion, or committing free text, counts. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`, `FieldTelemetryTests.Autocomplete_ShouldCountAChoiceButNotTheTyping_WhenTheUserTypesAndChooses`

## Not applicable

- Telling a browser's own move from the user's before the pointer has really moved in the window: the library learns the pointer's place from its real moves, so the first move a kind of pointer makes in a window counts as the user's, whoever sent it. The move's own `movementX` and `movementY` don't help: the test browsers report zero for real moves too.
- Down moving to an option on a list not yet loaded: it only opens the list, as the docs say, since the suggestions aren't there yet.
- Alt+Up closing an open list: it moves up instead; the pattern lists closing as optional, and few people know it in a text field.
- A click on the field opening the list without `OpenOnFocus`: it suggests as the user types, and a known list belongs in a select.
- A tap on the field opening the list without `OpenOnFocus`: the same reason as a click.
- An arrow on the field that opens the list: a select with `Filterable` has one, and the analyzer suggests that select (TB011) for an autocomplete given `Items` and `OpenOnFocus` with no `Search`, `FreeText`, `OnTextChanged`, `Columns` or `MinCharacters`.
- Page Up, Page Down, Home and End in the list: they're optional in the pattern, and Home and End stay with the text.
- Tab choosing the active option: the pattern's example doesn't, and the field settles what was typed.
- Escape clearing a closed field: it's optional in the pattern.
