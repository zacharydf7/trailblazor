# Tag input

Pattern: none; the WAI-ARIA Authoring Practices have no tag input, so it is a labeled text box beside a list of tags
with native remove buttons. With suggestions, the text box is an
[editable combobox with list autocomplete](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/examples/combobox-autocomplete-list/).

Familiar apps: the topics field of a GitHub repository, the recipient field of an email app, a blog editor's tags

## Keyboard

- [x] Enter adds what was typed, trimmed, as a tag. `TagInputTests.TagInput_ShouldAddTheTypedText_WhenEnterOrACommaIsPressed`
- [x] A separator, a comma by default, adds what was typed too, and isn't typed itself. `TagInputTests.TagInput_ShouldAddTheTypedText_WhenEnterOrACommaIsPressed`, `TagInputTests.TagInput_ShouldAddTheTypedText_WhenOneOfItsOwnSeparatorsIsTyped`
- [x] Holding Enter adds what was typed, or the active suggestion, once, and doesn't go on to submit the form. `ChoiceHeldEnterTests.TagInput_ShouldAddATagWithoutSubmittingItsForm_WhenEnterIsHeld`
- [x] Enter in the empty input submits the form. `TagInputTests.TagInput_ShouldSubmitTheForm_WhenEnterIsPressedInTheEmptyInput`
- [x] Backspace in the empty input removes the last tag. `TagInputTests.TagInput_ShouldRemoveTheLastTag_WhenBackspaceIsPressedInTheEmptyInput`
- [x] Left at the start of the input moves to the last tag's remove button, Left and Right move along the tags, and Right from the last returns to the input. `TagInputTests.TagInput_ShouldMoveAlongTheTagsAndRemoveThem_WhenArrowAndDeleteKeysArePressed`
- [x] On a tag, Home moves to the first tag and End back to the input. `TagInputTests.TagInput_ShouldMoveAlongTheTagsAndRemoveThem_WhenArrowAndDeleteKeysArePressed`
- [x] On a tag, Delete removes it and moves to the next, and Backspace removes it and moves to the one before. `TagInputTests.TagInput_ShouldMoveAlongTheTagsAndRemoveThem_WhenArrowAndDeleteKeysArePressed`, `TagInputTests.TagInput_ShouldRemoveTheTagAndMoveBack_WhenBackspaceIsPressedOnATag`, `TbTagInputTests.RemoveEvent_ShouldFocusTheTagThatTakesItsPlace_WhenATagIsRemovedByKey`
- [x] A key pressed before a removal has rendered leaves focus where the key put it, even on another tag, instead of the removal pulling it back. The removal moves focus only when its render takes away the button that still had focus, which is the removed tag's own. `TagInputLateRenderTests.TagInput_ShouldKeepFocusWhereAKeyMovedIt_WhenTheRemovalRendersAfterTheKey`, `TagInputLateRenderTests.TagInput_ShouldLeaveFocusOutOfTheField_WhenAKeyMovedItOutBeforeTheRender`, `TagInputLateRenderTests.TagInput_ShouldFocusTheNextTag_WhenAKeyLeftFocusOnTheRemovedTagsButton`, `TagInputLateRenderTests.TagInput_ShouldFocusTheTagAfterTheRemovedOne_WhenAKeyMovedToATagBeforeTheRender`, `TagInputLateRenderTests.TagInput_ShouldKeepFocusOnTheTagBefore_WhenAKeyMovedBackToItBeforeTheRender`, `TagInputLateRenderTests.TagInput_ShouldKeepFocusOnTheFirstTag_WhenHomeIsPressedAfterRemovingAMiddleOne`, `TagInputLateRenderTests.TagInput_ShouldKeepFocusOnTheLastTag_WhenTwoArrowsReachItBeforeTheRender`
- [x] Delete or Backspace pressed again on a tag whose removal hasn't rendered yet removes nothing more, even when another tag has the same text, since each removal names its tag rather than its position. `TagInputLateRenderTests.TagInput_ShouldRemoveOnlyTheFocusedTag_WhenDeleteIsPressedTwiceBeforeTheRender`, `TbTagInputTests.RemoveEvent_ShouldRemoveOnlyTheNamedTag_WhenTheSameKeyArrivesTwice`, `TbTagInputTests.RemoveEvent_ShouldRemoveOnlyTheNamedCopy_WhenTheValueRepeatsATagAndItsKeyArrivesTwice`, `tag-input.js`
- [x] Enter or Space on a tag presses its remove button, which removes it and moves to the next tag. `TbTagInputTests.RemoveAsync_ShouldMoveOnToTheNextTag_WhenTheButtonIsPressedFromTheKeyboard`
- [x] On a right-to-left page, Right moves from the input to the last tag. `TagInputTests.TagInput_ShouldMoveToTheLastTagWithRight_WhenThePageIsRightToLeft`
- [x] The remove buttons aren't tab stops, so the field is one stop in the tab order. `TbTagInputTests.Render_ShouldListEachTagWithANamedRemoveButtonOutOfTheTabOrder_WhenGivenTags`
- [x] With `Items` or `Search`, typing opens the list of suggestions, Down on the empty input opens it with suggestions for no text, Down and Up move through the suggestions, Enter adds the active one, Enter with none active adds what was typed, and Escape closes the list and keeps the text. `TagInputTests.TagInput_ShouldAddTheActiveSuggestionOrElseTheTypedText_WhenEnterIsPressed`, `TbTagInputSuggestionsTests.Browse_ShouldSuggestForTheInputsTextOnce_WhenTheListOpensWithoutTyping`
- [x] Up from the first suggestion wraps to the last, and Alt+Down opens the list without moving to a suggestion, even when it already holds some. `TagInputTests.TagInput_ShouldAddTheActiveSuggestionOrElseTheTypedText_WhenEnterIsPressed`
- [x] With `Search`, the browser holds back keystrokes until typing pauses for `DebounceDelay`, so the server hears one input and searches once, and no suggestion is active until Down or Up moves to one. `TagInputTests.TagInput_ShouldSearchOnceForTheTextTypedBeforeAPause_WhenGivenASearch`, `TbTagInputSuggestionsTests.Search_ShouldRunForTheTypedTextAndLeaveTheWaitToTheBrowser_WhenTheUserTypes`

## Pointer

- [x] Clicking a tag's remove button removes it and puts focus back in the input. `TagInputTests.TagInput_ShouldRemoveTheTagAndGoBackToTyping_WhenItsButtonIsClicked`
- [x] Clicking anywhere in the box, between the tags, focuses the input. `field-box.js`
- [x] Pasting text with separators or line breaks adds each part as a tag, and refused parts go back into the input, still separate, so adding them again checks each one on its own. If the field's separators are set to none, only the first refused part goes back. Long text goes to the server in parts, each under Blazor Server's 32 KB message limit, and is read as one. `TagInputTests.TagInput_ShouldAddEachPart_WhenAListIsPasted`, `TagInputTests.TagInput_ShouldAddEachTag_WhenTheTextPastedTakesSeveralMessages`, `TbTagInputTests.AddEvent_ShouldReadTheTextAsOne_WhenItComesInParts`, `TagInputTests.TagInput_ShouldCheckEachPutBackPartAgain_WhenTheyAreAddedAgain`, `TbTagInputTests.AddEvent_ShouldSplitTheTextAndPutBackTheRefusedParts_WhenItHoldsSeveralTags`
- [x] Leaving the field adds what was typed, but switching to another window doesn't. `TagInputTests.TagInput_ShouldAddTheTypedText_WhenFocusLeavesTheField`, `TagInputTests.TagInput_ShouldKeepTheTypedText_WhenTheWholeWindowLosesFocus`
- [x] Clicking a suggestion adds it as a tag, whole even when it holds a separator, and clears the typed text and the list. `TbTagInputSuggestionsTests.ChooseAsync_ShouldAddTheSuggestionAndDropTheList_WhenASuggestionIsChosen`, `TbTagInputSuggestionsTests.ChooseAsync_ShouldAddTheWholeSuggestion_WhenItHoldsASeparator`
- [x] `Clearable` shows a button that removes every tag, says which were removed and moves focus to the input, where text not yet added stays. `TbTagInputTests.Clear_ShouldRemoveEveryTagSayWhichAndFocusTheInput_WhenTheClearButtonIsClicked`, `TagInputTests.TagInput_ShouldRemoveEveryTagAndKeepTheTypedText_WhenTheClearButtonIsClicked`
- [x] Empty or with one row of tags, the box is as tall as a text field of its `Size`, at either density; more rows make it taller. `FieldSizeTests.Box_ShouldKeepATextFieldsHeight_WhenItHoldsNoChipsOrOneRow`

## Touch

- [x] Tapping a remove button removes its tag. `TouchTests.TagInput_ShouldRemoveATag_WhenItsRemoveButtonIsTapped`
- [ ] The on-screen keyboard's Enter or comma adds a tag. UNCONFIRMED
- [x] In a short window, as at 400% zoom, the suggestions open above the box when there's more room there, and shrink to the room on that side and scroll. The list shares the select's list styles, which the test covers through the select and the time picker. `CrampedListTests.List_ShouldFitTheRoomierSideAndScrollToItsLastOption_WhenNeitherSideHasRoomForAll`

## Focus

- [x] The label names the input and the list of tags, and each remove button is named "Remove" and its tag. `TbTagInputTests.Render_ShouldListEachTagWithANamedRemoveButtonOutOfTheTabOrder_WhenGivenTags`
- [x] Screen readers hear how to add a tag and reach the tags as the input's description. `TbTagInputTests.Render_ShouldDescribeTheInputWithHowToAddAndReachTags_WhenEditable`
- [x] Adding and removing a tag are read out. `TbTagInputTests.AddAsync_ShouldAddTheTrimmedTextAndAnnounceIt_WhenTextIsEntered`, `TbTagInputTests.RemoveAsync_ShouldRemoveTheTagAnnounceItAndFocusTheInput_WhenItsButtonIsClicked`
- [x] A tag that's already there, past the limit or refused by the check stays in the input with its message, and the input is marked invalid. `TagInputTests.TagInput_ShouldKeepARefusedTagInTheInputWithItsMessage_WhenItIsAlreadyThere`, `TbTagInputTests.AddAsync_ShouldRefuseTheTag_WhenTheFieldHasMaxTags`, `TbTagInputTests.AddAsync_ShouldShowTheChecksMessage_WhenTagValidationRefusesTheTag`
- [x] A disabled or read-only field shows its tags without remove buttons. `TbTagInputTests.Render_ShouldOfferNoWayToChangeTheTags_WhenDisabledOrReadOnly`
- [x] A static form posts the tags. `TagInputTests.TagInput_ShouldPostItsTags_WhenUsedInAStaticForm`
- [x] `Start` and `End` content sit in the box before the tags and after the input, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] In forced colors, the box keeps its border and each tag keeps a chip's outline. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`, `ChipTests.Chip_ShouldKeepAnOutlineAndMarkTheSelectedOne_WhenColorsAreForced`
- [x] In forced colors, the open list of suggestions has a border on every side and the active suggestion keeps its outline, through the `tb-select__listbox` styles it shares with the autocomplete. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`, `AutocompleteTests.ActiveOption_ShouldKeepItsOutline_WhenColorsAreForced`
- [x] With `Items` or `Search`, the input is a combobox that controls a listbox named by the label; without them, and on a static page, it stays a plain text box and the server doesn't hear each keystroke. If `Items` or `Search` arrive after the first render, the script is attached again with the list. `TbTagInputSuggestionsTests.Render_ShouldMakeTheInputAComboboxThatControlsTheList_WhenGivenItems`, `TbTagInputSuggestionsTests.Render_ShouldLeaveTheInputAPlainTextBox_WhenItSuggestsNothing`, `TbTagInputSuggestionsTests.Render_ShouldOfferNoList_WhenThePageIsStatic`, `TbTagInputSuggestionsTests.Items_ShouldAttachTheScriptAgainWithTheList_WhenTheyArriveAfterTheFirstRender`
- [x] `Items` are filtered by the typed text, ignoring case and accents, and the list leaves out tags already added and repeats that differ only in case, up to `MaxItems`. `TbTagInputSuggestionsTests.Items_ShouldSuggestMatchesIgnoringCaseAndAccentsWithoutTheTagsAdded_WhenTheUserTypes`, `TbTagInputSuggestionsTests.Search_ShouldSuggestATagOnce_WhenItsResultsRepeatItInAnotherCase`, `TbTagInputSuggestionsTests.MaxItems_ShouldCapTheSuggestions_WhenMoreMatch`
- [x] A chosen suggestion is checked as a typed tag is: one past `MaxTags` goes back into the input with the message. Adding what was typed drops its suggestions. `TbTagInputSuggestionsTests.ChooseAsync_ShouldPutTheSuggestionBackWithTheMessage_WhenTheFieldIsFull`, `TbTagInputSuggestionsTests.AddAsync_ShouldAddTheTypedTextAndDropItsSuggestions_WhenNoSuggestionIsChosen`
- [x] A removed tag is suggested again: an open list searches again at once, and a closed one when it next opens. A tag the app adds through `Value` drops the suggestions, so the next open leaves it out. `TbTagInputSuggestionsTests.RemoveAsync_ShouldSuggestTheRemovedTagAgain_WhenTheListIsOpen`, `TbTagInputSuggestionsTests.RemoveAsync_ShouldSuggestTheRemovedTagOnTheNextOpen_WhenTheListIsClosed`, `TbTagInputSuggestionsTests.Value_ShouldNotSuggestATagTheAppAdded_WhenTheListOpensAgain`
- [x] Leaving the field with text still waiting out `DebounceDelay` adds it as a tag without searching for it. `TagInputTests.TagInput_ShouldAddTheWaitingTextWithoutSearchingForIt_WhenTabLeavesTheField`
- [x] A list taken out of the page while open, as when the field stops suggesting, leaves Escape to the page and no suggestion active, and a later removal starts no search and announces only the removal. `TagInputTests.TagInput_ShouldLeaveEscapeToThePage_WhenItsOpenListIsTakenAway`, `TbTagInputSuggestionsTests.RemoveAsync_ShouldSearchNothing_WhenTheFieldStoppedSuggestingWithItsListOpen`
- [x] Typing again, or adding a tag, cancels a running `Search` through its token and drops its late results. `TbTagInputSuggestionsTests.Search_ShouldCancelTheRunningSearchAndDropItsResults_WhenTheUserTypesAgain`, `TbTagInputSuggestionsTests.Search_ShouldBeCanceled_WhenATagIsAddedWhileItRuns`
- [x] While a search runs the list is `aria-busy` and says "Searching…", one still running after half a second reads it out, and the number of suggestions is read when it changes. Text shorter than `MinCharacters` asks for more without searching, and `Labels` replaces the list's words. `TbTagInputSuggestionsTests.Search_ShouldSaySearchingOnce_WhenItTakesLongerThanHalfASecond`, `TbTagInputSuggestionsTests.Search_ShouldAskForMoreTypingWithoutSearching_WhenTheTextIsShorterThanMinCharacters`, `TbTagInputSuggestionsTests.Labels_ShouldReplaceTheListsWords_WhenGiven`
- [x] A failed search shows and reads its message and raises `OnSearchFailed`, and typing again searches again. `TbTagInputSuggestionsTests.Search_ShouldShowAndSayItFailedAndRaiseOnSearchFailed_WhenTheSearchThrows`
- [x] Both testing kits search, read the suggestions and choose one, and a suggestion the list doesn't show throws with the names it does. `TagInputTests.TagInput_ShouldChooseSuggestionsWithoutTheAddedTags_WhenTheTestingHelperSearches`, `TbTagInputSuggestionsTests.ChooseAsync_ShouldThrowListingTheSuggestions_WhenNoneHasTheName`
- [x] Playwright's `RemoveAsync` waits until the page is interactive. `HelperWaitTests.TagInput_ShouldRemoveTheTagOnceInteractive_WhenThePageIsStillPrerendered`
- [x] The message shown in place of suggestions describes the list instead of being an option, so screen readers don't hear a disabled option and a test counting options gets none. `TbTagInputSuggestionsTests.Render_ShouldDescribeTheListByTheMessageInsteadOfAnOption_WhenNothingMatches`
- [x] A tag's text runs the way its first letter does. `TbTagInputTests.Render_ShouldListEachTagWithANamedRemoveButtonOutOfTheTabOrder_WhenGivenTags`

## Telemetry

- [x] With a `TelemetryName`, adding and removing tags count `add` and `remove`, in place of `change`, and the clear button counts one `remove`. `FieldTelemetryTests.TagInput_ShouldCountAddAndRemoveButNotChange_WhenTheUserAddsAndRemovesATag`

## Not applicable

- Editing a tag in place: remove it and type it again, as most tag fields do.
- Reordering tags by dragging: tags keep the order they were added in.
