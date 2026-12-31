# List box

Pattern: [Listbox](https://www.w3.org/WAI/ARIA/apg/patterns/listbox/)

Familiar apps: a native `<select size>`, the list panes in Windows dialogs and macOS Finder

## Keyboard

- [x] Down and Up move through the options, skip disabled ones, and choose in a single-selection list. `ListBoxTests.ListBox_ShouldChooseTheOptionItMovesTo_WhenTheArrowKeysAreUsed`
- [x] The keys and type-ahead stop on a disabled option that has a `DisabledReason` or `ItemDisabledReason` and leave the value alone there; a range chosen through it leaves it out. The reason shows under the option and describes it, without being part of its name. `OptionReasonTests.ListBox_ShouldKeepItsValue_WhenTheKeysReachAnOptionThatSaysWhyItIsOff`, `OptionReasonTests.MultiListBox_ShouldLeaveOutTheOptionsThatAreOff_WhenARangeIsChosen`, `ListBoxItemsTests.ItemDisabledReason_ShouldDescribeTheOptionItCantChoose_WhenTheItemIsDisabled`
- [x] `ItemAttributes` adds attributes to an item's option, whose `id` it can set. `ListBoxItemsTests.ItemDisabledReason_ShouldDescribeTheOptionItCantChoose_WhenTheItemIsDisabled`
- [x] Home and End go to the first and last option, and choose in a single-selection list. `ListBoxTests.ListBox_ShouldChooseTheOptionItMovesTo_WhenTheArrowKeysAreUsed`
- [x] Page Up and Page Down move the active option by as many options as the list shows, instead of only scrolling the list away from it, and choose in a single-selection list. `ListBoxKeysTests.ListBox_ShouldMoveByTheRowsShownAndChoose_WhenPageKeysArePressed`, `ListBoxKeysTests.MultiListBox_ShouldMoveWithoutChoosing_WhenPageKeysArePressed`, `ListBoxKeysTests.ListBox_ShouldStopAtTheEndsOfTheList_WhenPageKeysReachThem`
- [x] Typing letters jumps to the option that starts with them. `ListBoxTests.ListBox_ShouldJumpToTheOptionTyped_WhenLettersAreTyped`
- [x] Typing in a `Filterable` list box's filter shows only the options that match, ignoring case and accents, and reads out "No matches" when none does. Turning `Filterable` off shows every option again. `ListBoxFilterTests.Filter_ShouldShowOnlyOptionsThatMatchIgnoringCaseAndAccents_WhenTyped`, `ListBoxFilterTests.Filterable_ShouldShowEveryOptionAgain_WhenTurnedOffWhileFiltered`
- [x] The filter finds an option by its `Keywords`, or an item by its `ItemKeywords`, as well as by its text. `ListBoxFilterTests.Filter_ShouldFindAnOptionByItsKeywords_WhenTyped`, `ListBoxItemsTests.Render_ShouldPutEachItemsKeywordsOnItsOptionForTheFilter_WhenGivenItemKeywords`
- [x] The filter runs again when an option arrives or its text or keywords change. `ListBoxFilterTests.Filter_ShouldHideEmptyGroupsAndOptionsAddedLater_WhenTheyDontMatch`, `ListBoxFilterTests.Filter_ShouldRunAgain_WhenAnOptionsTextOrKeywordsChange`
- [x] As the filter changes how many options match, the new count is read out, such as "Results: 3". `ListBoxFilterTests.Filter_ShouldReadOutHowManyOptionsMatch_WhenTheNumberChanges`
- [x] Down Arrow in the filter moves into the list, where the keys reach only the options it shows, and Ctrl+A in a multiple-selection list chooses only those. `ListBoxFilterTests.Filter_ShouldMoveIntoTheListAndChooseOnlyShownOptions_WhenDownIsPressed`, `ListBoxFilterTests.CtrlA_ShouldChooseOnlyTheShownOptions_WhenAFilterNarrowsAMultipleList`
- [x] Pressing the same letter quickly cycles through the options that start with it, and "aa" still finds an option that starts with that letter doubled, unless the first press landed on it. Typing on, as in "aar", always finds it. `TypeAheadTests.ListBox_ShouldStepThroughTheOptionsStartingWithALetter_WhenItIsPressedQuickly`, `TypeAheadTests.ListBox_ShouldFindTheOptionWithADoubledLetter_WhenOneStartsWithIt`, `TypeAheadTests.ListBox_ShouldStepPastTheOptionWithADoubledLetter_WhenItIsAlreadyOnIt`, `TypeAheadTests.ListBox_ShouldFindTheOptionWithADoubledLetter_WhenTypingGoesOnFromIt`
- [x] Typing faster than the server can show each choice still chooses the option typed last. `TypeAheadTests.ListBox_ShouldChooseTheOptionTypedLast_WhenTheServerHasntShownTheChoiceBefore`
- [x] Different letters that match nothing leave the active option where it is. `TypeAheadTests.ListBox_ShouldStayOnTheOption_WhenDifferentLettersMatchNothing`
- [x] A Space typed mid-word is part of the search. `listbox.js`
- [x] In a multiple-selection list, the arrows move without choosing, and Space toggles the active option. `ListBoxTests.MultiListBox_ShouldToggleWithSpaceAndExtendWithShift_WhenTheKeysAreUsed`
- [x] In a multiple-selection list, Shift+Down and Shift+Up also choose the option they move to. `ListBoxTests.MultiListBox_ShouldToggleWithSpaceAndExtendWithShift_WhenTheKeysAreUsed`
- [x] Shift+Down and Shift+Up only ever choose an option, never unchoose it, so pressing them back and forth faster than the page updates keeps every option they reached chosen. `SlowLinkListBoxTests.MultiListBox_ShouldKeepAnOptionShiftAddedTwice_WhenTheFirstHasntBeenDrawnYet`
- [x] In a multiple-selection list, Shift+Home and Shift+End choose the options from the active one to the first or last, with Ctrl or Cmd too, as one change to the value, and move there. `ListBoxKeysTests.MultiListBox_ShouldChooseFromTheActiveOptionToTheLast_WhenShiftEndIsPressed`, `ListBoxKeysTests.MultiListBox_ShouldChooseFromTheActiveOptionToTheFirst_WhenCtrlShiftHomeIsPressed`
- [x] In a multiple-selection list, Shift+Space chooses the options from the one last chosen or toggled, by a key or a click, to the active one. `ListBoxKeysTests.MultiListBox_ShouldChooseFromTheOptionLastChosen_WhenShiftSpaceIsPressed`
- [x] In a multiple-selection list, Ctrl+A or Cmd+A chooses every enabled option as one change to the value. A read-only list stays as it is, and a single-selection list leaves the keys to the page. `ListBoxKeysTests.MultiListBox_ShouldChooseEveryEnabledOptionAsOneChange_WhenCtrlAIsPressed`, `ListBoxKeysTests.MultiListBox_ShouldLeaveTheValueAlone_WhenItIsReadOnlyAndCtrlAIsPressed`, `ListBoxKeysTests.ListBox_ShouldLeaveCtrlAToThePage_WhenOnlyOneOptionCanBeChosen`, `TbListBoxTests.ChooseAll_ShouldKeepWhatIsChosenAndSkipDisabledOptions_WhenCalled`, `TbListBoxTests.ChooseAll_ShouldChooseNothing_WhenTheListIsDisabledOrReadOnly`, `ListBoxKeysTests.MultiListBox_ShouldLeaveCtrlShiftAToThePage_WhenItIsPressed`
- [x] A disabled list ignores the keys. `listbox.js`

## Pointer

- [x] Clicking an option chooses it. `ListBoxTests.ListBox_ShouldChooseTheOption_WhenItIsClicked`
- [x] Options made from `Items` work as `TbOption` children do: clicks, the keys, type-ahead, groups and disabled items, in both list boxes and on a static page. `ListBoxTests.ListBox_ShouldTreatItsItemsAsOptions_WhenTheyComeFromItems`, `ListBoxItemsTests.Choose_ShouldTakeTheItem_WhenItsOptionIsChosen`, `ListBoxItemsTests.Choose_ShouldRefuseTheItem_WhenItemDisabledSaysItCantBeChosen`, `ListBoxItemsTests.Render_ShouldListEachGroupUnderItsName_WhenGivenItemGroup`, `ListBoxItemsTests.Render_ShouldShowTheTemplateAndNameTheOptionByItsText_WhenGivenItemTemplate`, `ListBoxItemsTests.Render_ShouldListTheItemsAfterTheOptionChildren_WhenGivenBoth`, `ListBoxItemsTests.Render_ShouldListTheItemsAddedToTheList_WhenRenderedAgain`, `ListBoxItemsTests.Render_ShouldSayTheListIsEmpty_WhenItsItemsBecomeEmpty`, `ListBoxItemsTests.Render_ShouldMakeNativeOptionsInTheirGroups_WhenRenderedStatically`
- [x] Clicking the chosen option of a single-selection list keeps it. `TbListBox.cs`
- [x] Clicking an option of a multiple-selection list toggles it. `TbListBoxTests.Click_ShouldToggleEachOption_WhenAMultipleListboxsOptionsAreClicked`
- [x] In a multiple-selection list, Shift+click adds the enabled options from the active one through the clicked one, in either direction, as one change to the value. `ListBoxKeysTests.MultiListBox_ShouldChooseTheRangeAsOneChange_WhenAnOptionIsShiftClicked`, `ListBoxKeysTests.MultiListBox_ShouldChooseTheRangeUpward_WhenTheShiftClickedOptionIsAboveTheLastOne`, `ListBoxKeysTests.MultiListBox_ShouldKeepWhatIsChosen_WhenARangeIsShiftClickedOverIt`, `TbListBoxTests.ChooseRange_ShouldMakeOneChangeOnceTheLastBatchIsIn_WhenTheRangeArrivesInBatches`
- [x] On a list of a thousand options, Ctrl+A and a Shift+click across them all work over a server circuit. `ListBoxKeysTests.MultiListBox_ShouldChooseEveryOption_WhenCtrlAIsPressedOnAVeryLongList`, `ListBoxKeysTests.MultiListBox_ShouldChooseTheRange_WhenItCrossesAVeryLongList`
- [x] Clicking a disabled option does nothing. `TbOption.razor`
- [x] In forced colors, a disabled option is in the system's gray text color. `ForcedColorsTests.Example_ShouldShowEachDisabledControlAsDisabled_WhenColorsAreForced`
- [x] In forced colors, the selected option of a single-choice list takes the system's highlight colors. `ListBoxTests.SelectedOption_ShouldTakeTheHighlight_WhenColorsAreForced`
- [x] A disabled list's options can't be chosen. `TbListBoxTests.Click_ShouldLeaveTheValue_WhenTheListboxIsDisabled`
- [x] A read-only list keeps its value. `TbListBoxTests.Click_ShouldKeepTheValue_WhenReadOnly`
- [x] With `Fill`, the list is as tall as its container, and the options past it scroll with the wheel or the scroll bar. `ListBoxTests.Fill_ShouldMakeTheListAsTallAsItsContainerAndScrollTheRest_WhenSet`
- [x] With `Fill` and a padding of its own, the list still fits its container. `HeldInTests.Part_ShouldFitItsPane_WhenItFillsAndHasAPadding`

## Touch

- [x] A tap chooses through the same click handler, and a swipe scrolls the list without choosing. `listbox.js`
- [x] Each `Size` steps the options' height with density, and a small option stays at least 24px high. `SizeTests.Size_ShouldStepThePartsHeightWithDensity_WhenSmallMediumOrLarge`
- [x] The list is as tall as `Rows` whole options, even under an app's box-sizing reset. `ListBoxTests.ListBox_ShouldBeAsTallAsRowsWholeOptions_WhenShownWithOrWithoutABoxSizingReset`

## Focus

- [x] The first focus puts the active option on the chosen one, or the first, without choosing it. `listbox.js`
- [x] In a single-selection list, focus coming back puts the active option on the chosen one when the value changed while focus was away, unless a press on an enabled option brought focus back. With the value unchanged, focus coming back leaves the active option and the scroll position alone. `ListBoxKeysTests.ListBox_ShouldPutTheActiveOptionOnTheChosenOne_WhenFocusComesBackAfterTheValueChanged`, `ListBoxKeysTests.ListBox_ShouldChooseThePressedOption_WhenAPressBringsFocusBackAfterTheValueChanged`, `ListBoxKeysTests.ListBox_ShouldPutTheActiveOptionOnTheChosenOne_WhenADisabledOptionIsPressed`, `ListBoxKeysTests.ListBox_ShouldPutTheActiveOptionOnTheChosenOne_WhenFocusComesBackAfterAnEarlierPress`, `ListBoxKeysTests.ListBox_ShouldPutTheActiveOptionOnTheChosenOne_WhenAnEarlierPressBecameAScroll`, `ListBoxKeysTests.ListBox_ShouldKeepItsScrollPosition_WhenFocusComesBackWithTheValueUnchanged`
- [x] Focus stays on the list, and `aria-activedescendant` names the active option. `ListBoxTests.ListBox_ShouldChooseTheOptionItMovesTo_WhenTheArrowKeysAreUsed`
- [x] When one change chooses several options, such as Ctrl+A or a Shift+click, the number chosen is read out, such as "3 selected"; choosing one option, as Shift+Down does, reads nothing out. `TbListBoxTests.ChooseAll_ShouldReadOutHowManyAreChosen_WhenEveryOptionIsChosen`, `TbListBoxTests.ChooseRange_ShouldReadOutHowManyAreChosen_WhenARangeChoosesSeveral`, `TbListBoxTests.ChooseRange_ShouldReadNothingOut_WhenItChoosesOneOption`, `TbListBoxTests.Labels_ShouldWordTheSelectedCount_WhenGiven`
- [x] The active option scrolls into view. `ListBoxTests.ListBox_ShouldScrollTheActiveOptionIntoView_WhenItIsBelowTheRowsShown`
- [x] Pressing an option makes it active before focus arrives, so the list doesn't scroll away from it. `listbox.js`
- [x] The active option's ring goes when focus leaves. `ListBoxTests.ListBox_ShouldDropTheActiveOptionsRing_WhenFocusLeaves`
- [x] Clicking the label focuses the list. `ListBoxTests.ListBox_ShouldTakeFocus_WhenItsLabelIsClicked`
- [x] A disabled list is out of the tab order. `TbListBoxBase.razor`
- [x] A list with no options shows its message in place of them, and the message describes the list instead of being an option, so screen readers don't hear a disabled option and a test counting options gets none. `TbListBoxTests.Render_ShouldDescribeTheListByAMessageThatIsntAnOption_WhenItHasNoOptions`

## Telemetry

- [x] With a `TelemetryName`, choosing one option counts one `change` with `trailblazor.input` when it changes the value; choosing several at once counts `select_all` or `select_range` instead. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, `TelemetryOutcomeTests.ListBox_ShouldCountEachChoiceAndHowItWasMade_WhenItHasATelemetryName`, `TelemetryOutcomeTests.MultiListBox_ShouldCountOneUseWithItsAction_WhenSeveralOptionsAreChosenAtOnce`, `TelemetryOutcomeTests.MultiListBox_ShouldCountOneUseWithItsAction_WhenARangeIsChosen`
- [x] With `TimeInteractions` on and a `TelemetryName`, the browser times each choice of one option, by a click or by a key such as an arrow, from the click or key to the paint after the app has handled it, which is when the field's `data-commits` changes, and it's recorded in `trailblazor.interaction.duration` under `TbListBox`. A multiple list box carries no mark, since its ranges change that count without a click, and neither does a disabled, read-only or static one. A held arrow key isn't timed, since each repeat chooses another option. `InteractionTimingTests.ListBox_ShouldTimeTheArrowKeysChoiceUntilTheAppAnswers_WhenItsHandlerTakesAWhile`, `InteractionTimingTests.ListBox_ShouldRecordNoTime_WhenItHasNoTelemetryName`, `InteractionTimingTests.ListBox_ShouldRecordNoTime_WhenTheArrowKeyIsHeldDown`, `InteractionDurationTests.ListBox_ShouldCarryTheMarkOnlyWhileItTakesOneChoiceAtATime_WhenTimingIsOn`, `InteractionDurationTests.ListBox_ShouldCountTheChoiceOnceTheAppHasTakenIt_WhenAnOptionIsClicked`, `InteractionDurationTests.Mark_ShouldBeLeftOff_WhenTabsChipsAndListBoxesRenderStatically`, `InteractionDurationTests.Root_ShouldRecordTheTabsChipsAndListBoxesTimes_WhenTheyWereShown`

## Not applicable

- Plain click clearing the other choices, as in a native multiple-selection list: each click toggles, like the boxes it shows.
- A custom list when rendered statically: it's a native list, which brings the browser's own behavior. `ListBoxTests.ListBox_ShouldPostTheChosenOptions_WhenUsedInAStaticForm`
