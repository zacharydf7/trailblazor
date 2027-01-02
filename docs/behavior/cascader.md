# Cascader

Pattern: [Editable combobox with list autocomplete](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/examples/combobox-autocomplete-list/), with one listbox for each level

Familiar apps: the country, region and city pickers on shipping forms, Ant Design's and Element's cascaders

## Keyboard

- [x] Down and Up open the lists, then move within the active list. `CascaderTests.Cascader_ShouldChooseAPathWithTheKeys_WhenRightOpensEachLevel`
- [x] Right opens the active choice's list and moves into it, and Left goes back to the choice that opened it. `CascaderTests.Cascader_ShouldChooseAPathWithTheKeys_WhenRightOpensEachLevel`
- [x] Enter on a choice with more opens its list, and with `AllowParents` also chooses it; on the end of a path, Enter chooses it and closes the lists. `CascaderTests.Cascader_ShouldChooseAPathWithTheKeys_WhenRightOpensEachLevel`, `CascaderTests.Cascader_ShouldOpenWithoutChoosing_WhenRightBrowsesAParentThatCanBeChosen`
- [x] Holding Enter acts on one choice: it doesn't go on to choose in the list it opens, or to submit the form once the lists close. `ChoiceHeldEnterTests.Cascader_ShouldOpenOneLevel_WhenEnterIsHeld`, `ChoiceHeldEnterTests.Cascader_ShouldChooseWithoutSubmittingItsForm_WhenEnterIsHeldAtTheEndOfAPath`
- [x] Right opens a list without choosing it, even with `AllowParents`, and moves into the new list even when it has the same number and kinds of choices as the one it replaced. `CascaderTests.Cascader_ShouldOpenWithoutChoosing_WhenRightBrowsesAParentThatCanBeChosen`, `CascaderTests.Cascader_ShouldMoveIntoTheNewList_WhenRightOpensASiblingOfTheSameShape`
- [x] In a right-to-left page, Left opens the next list and Right goes back. `CascaderTests.Cascader_ShouldSwapTheArrows_WhenThePageIsRightToLeft`
- [x] While a choice is active, Home and End move to the first and last choice of its list, and Left and Right move between levels; with none active, all four stay with the text box and move its caret. `CascaderTests.Cascader_ShouldMoveToTheEndsOfTheActiveList_WhenHomeOrEndIsPressedWithAChoiceActive`, `CascaderTests.Cascader_ShouldChooseAPathWithTheKeys_WhenRightOpensEachLevel`, `CascaderTests.Cascader_ShouldLeaveTheCaretKeysToTheText_WhenNoChoiceIsActive`
- [x] Escape closes the lists, and closed lists stay hidden. `CascaderTests.Cascader_ShouldHideItsLists_WhenClosed`
- [x] Typing searches every level, ignoring case and accents, and lists the matching paths. `TbCascaderTests.Typing_ShouldSearchEveryLevelIgnoringAccents_WhenTheUserTypes`
- [x] A choice's `Keywords` find it and the choices under it, and aren't shown. `TbCascaderTests.Typing_ShouldFindAChoiceAndThoseUnderItByTheirKeywords_WhenTheUserTypes`

## Pointer

- [x] A chevron at the field's end shows that the field opens, and only where it can: not on a static page. `TbCascaderTests.Render_ShouldShowAChevronBesideTheInput_WhenInteractive`, `TbCascaderTests.Render_ShouldShowNoChevron_WhenRenderedStatically`
- [x] A click on the field, its chevron included, opens the lists, and a click on a choice opens its list or chooses it. `CascaderTests.Cascader_ShouldChooseAPathByClicking_WhenEachLevelIsClicked`, `CascaderTests.Cascader_ShouldOpenItsLists_WhenTheChevronIsClicked`
- [x] A disabled choice can't be opened or chosen. `TbCascaderTests.Pick_ShouldDoNothing_WhenTheChoiceIsDisabled`
- [x] Moving the pointer over a choice makes it the active one, and a pointer that rests over a list leaves the active choice to the keys when the list scrolls under it: a move that the browser sends for the scroll, with the pointer where it was, is left alone, such as the one WebKit sends a moment after a scroll. A move straight across to the next list is the pointer's own. `RestingPointerTests.Cascader_ShouldLeaveTheActiveOptionToTheKeys_WhenItsListScrollsUnderARestingPointer`, `RestingPointerTests.Cascader_ShouldFollowThePointer_WhenItMovesStraightAcrossToTheNextList`
- [x] The pointer's place is kept for each window and each kind of pointer, so a pointer that rests over the list is still known to rest after a move elsewhere: by a finger while the mouse rests, or in another of the app's windows where each window has a pointer of its own, as in a test browser. The lists share the script that keeps it. `resting-pointer.js`, `RestingPointerTests.Autocomplete_ShouldLeaveTheActiveOptionToTheKeys_WhenAnotherPointerMovedInAnotherWindowSince`
- [x] In right-to-left text, the chevron on a choice that opens a list mirrors, so it points at that list. `TbCascaderTests.Render_ShouldMirrorTheChevronOfAChoiceThatOpensAList_WhenCalled`

## Touch

- [x] The same taps work; nothing needs hover. `TbCascader.razor`
- [x] In a short window, as at 400% zoom, the lists open above the box when there's more room there, and shrink to the room on that side and scroll. `CrampedListTests.List_ShouldFitTheRoomierSideAndScrollToItsLastOption_WhenNeitherSideHasRoomForAll`

## Focus

- [x] Focus stays in the input, and `aria-activedescendant` names the active choice in whichever list it's in, with `aria-controls` naming that list, or the results while the user searches. `CascaderTests.Cascader_ShouldChooseAPathWithTheKeys_WhenRightOpensEachLevel`, `TbCascaderTests.Typing_ShouldSearchEveryLevelIgnoringAccents_WhenTheUserTypes`, `CascaderTests.Helper_ShouldChooseAgain_WhenTheNextPathTakesAnotherBranch`
- [x] A value given from code shows its path and opens its levels. `TbCascaderTests.Render_ShouldShowTheValuesPathAndOpenItsLevels_WhenGivenAValue`
- [x] A value that no choice has shows as `UnmatchedText` or its own text, can be cleared, and stays when the field is left as it was. Its path shows once a choice with that value arrives, and a new `UnmatchedText` answer shows too. A value type's default that no choice has looks empty. A static page shows, and so posts, the value's own text. `TbCascaderTests.Render_ShouldShowAValueNoChoiceHasAndOfferToClearIt_WhenItLeftTheTree`, `TbCascaderTests.Change_ShouldKeepAValueNoChoiceHas_WhenTheFieldIsLeftUnchanged`, `TbCascaderTests.Render_ShouldShowTheValuesPath_WhenItsChoicesArriveLater`, `TbCascaderTests.Render_ShouldLookEmpty_WhenNoChoiceHasAValueTypesDefault`, `TbCascaderTests.Render_ShouldShowTheNewTextOfAValueNoChoiceHas_WhenItsNameArrivesLater`, `TbCascaderTests.Render_ShouldShowTheValuesOwnText_WhenNoChoiceHasItOnAStaticPage`
- [x] Setting `Open` opens or closes the lists, a disabled or read-only field stays closed and says so through `OpenChanged`, and choices the app loads as the lists open can be chosen. `TbCascaderTests.Open_ShouldOpenTheListsAndReportTheOnesThatStayClosed_WhenTheParentSetsIt`, `TbCascaderTests.Helper_ShouldChooseAmongTheChoicesTheAppLoads_WhenTheyLoadAsTheListsOpen`, `CascaderTests.Open_ShouldOpenAndCloseTheLists_WhenTheAppSetsIt`, `CascaderTests.Cascader_ShouldShowTheChoicesTheAppLoads_WhenItsListsOpen`
- [x] A choice that closes the lists reaches the app before `OpenChanged` does, so a cascader that its choice removes still gives it, on a server, in WebAssembly and in bUnit. `PopupRemovedTests.Cascader_ShouldReportItsClose_WhenItsChoiceRemovesIt`, `TrailblazorMarkupTests.Cascader_ShouldReportItsClose_WhenTheChoiceRemovesOrReplacesTheCascader`
- [x] When a browser fills in a path while focus is elsewhere, the field takes it and the lists stay closed. `CascaderTests.Cascader_ShouldTakeThePathAndKeepItsListsClosed_WhenTheBrowserFillsItInWithoutFocus`
- [x] Leaving the field takes a path typed in full, and otherwise puts the value's path back. `TbCascaderTests.Change_ShouldTakeAPathTypedInFull_WhenTheFieldIsLeft`, `TbCascaderTests.Change_ShouldPutTheValuesPathBack_WhenTheTextIsNoPath`
- [x] `Start` and `End` content sit in the box before and after the input, with `End` before the field's own buttons, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] The active option is outlined, since focus stays in the field. `CascaderTests.ActiveOption_ShouldBeOutlined_WhenTheKeysMoveToIt`
- [x] As well as its tint, each open option on the path has a bar at its start with 3:1 contrast in every palette and theme (WCAG 1.4.1 and 1.4.11). `MoreContrastTests.ChosenPart_ShouldHaveAMarkBesideItsTint_WhenNoContrastPreferenceIsSet`, `TokensTests.TextTokens_ShouldMeetContrastMinimum_WhenAPaletteAndThemeAreApplied`
- [x] In forced colors, each open option on the path, its arrow included, takes the system's highlight colors, the active option keeps its outline, also when it is the open one, and the popup keeps its border. `CascaderTests.OpenOption_ShouldTakeTheHighlight_WhenColorsAreForced`, `ForcedColorsTests.MutedText_ShouldTakeTheHighlightsTextColor_WhenItsPartIsHighlighted`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`
- [x] The popup fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`
- [x] When no path matches, the message describes the results list instead of being an option, so screen readers don't hear a disabled option and a test counting options gets none. `TbCascaderTests.Typing_ShouldSayNothingMatches_WhenNoPathHasTheText`
- [x] With no choices, the first list says so, or what `Labels.Empty` says, in a message that describes the list. `TbCascaderTests.Render_ShouldSayThereIsNothingToChooseFrom_WhenItHasNoItems`
- [x] A cascader that leaves the page while its lists are open, as when Blazor resumes the page on a new circuit, leaves Escape to the rest of the page. `ResumeTests.Dialog_ShouldStillCloseWithEscape_WhenThePageResumesWithACascaderOpen`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- Telling a browser's own move from the user's before the pointer has really moved in the window: the library learns the pointer's place from its real moves, so the first move a kind of pointer makes in a window counts as the user's, whoever sent it. The move's own `movementX` and `movementY` don't help: the test browsers report zero for real moves too.
- Loading a level's choices on demand: `Items` holds the whole tree; an app with a very large tree can use a tree select.
- Choosing several paths: a cascader holds one value.
