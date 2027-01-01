# Tree select

Pattern: a field whose combobox button opens a [Dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/) popup holding a [Tree view](https://www.w3.org/WAI/ARIA/apg/patterns/treeview/), as a select opens its list; `TbMultiTreeSelect` holds a tree with checkboxes

Familiar apps: the folder picker in Google Drive's move dialog, the category picker in online stores and the location picker in issue trackers

## Keyboard

- [x] Enter or Space on the field opens the tree, with focus in its filter box when it has one, and Tab moves from the filter box into the tree. `TreeSelectTests.TreeSelect_ShouldChooseFromTheKeyboardAndReturnToTheField_WhenOpened`
- [x] The tree opens at the chosen item, wherever focus was when it last closed: the branches above the item open, the item scrolls into view, and it has focus when there's no filter box. A multi tree select opens where it was left. `TbTreeSelectTests.Open_ShouldScrollToTheChosenItemAndOpenTheBranchesAboveIt_WhenItHasAValue`, `TbTreeSelectTests.Close_ShouldMakeTheChosenItemTheTabStopAgain_WhenAnotherRowHadFocus`, `TbMultiTreeSelectTests.Close_ShouldKeepTheTabStopWhereItWas_WhenRowsAreChecked`, `TreeSelectTests.TreeSelect_ShouldFocusItsChoice_WhenItOpensWithoutAFilterBox`, `TreeVirtualizeTests.TreeSelect_ShouldOpenAtItsChoiceAndReachTheOthers_WhenItsTreeIsVirtualized`
- [x] Focus in the filter box doesn't scroll the tree, so the chosen item stays in view even when the popup closes and opens again at once. `TreeVirtualizeTests.TreeSelect_ShouldStayAtItsChoice_WhenItClosesAndOpensAtOnce`
- [x] On a slow connection, without a filter box, the chosen item gets focus only once the tree takes keys, so the first arrow key moves from it. `TreeSelectTests.TreeSelect_ShouldFocusItsChoiceOnceItTakesKeys_WhenTheTreesScriptArrivesLate`
- [x] The tree takes its own keys: the arrows move and open or close branches. `TreeSelectTests.TreeSelect_ShouldChooseFromTheKeyboardAndReturnToTheField_WhenOpened`
- [x] Enter on an item chooses it, closes the tree and returns focus to the field. `TreeSelectTests.TreeSelect_ShouldChooseFromTheKeyboardAndReturnToTheField_WhenOpened`
- [x] Escape closes the tree without choosing and returns focus to the field. `TreeSelectTests.TreeSelect_ShouldCloseWithoutChoosing_WhenEscapeIsPressed`
- [x] Down Arrow in the filter box moves into the tree, to the first match of what's typed, or else to the row Tab would reach: the last one focused, the chosen item or the first one. `TreeSelectTests.Filter_ShouldMoveToTheFirstMatch_WhenDownArrowIsPressed`, `TreeSelectTests.Filter_ShouldMoveToTheChosenItemOrTheFirst_WhenDownArrowIsPressedWithoutAFilter`
- [x] The tree filters once typing pauses for 200 ms. Down Arrow is the only one of its keys that reaches the server, and it sends any text still waiting first, so it moves to a match of everything typed. `TreeSelectTests.Filter_ShouldMoveToAMatchOfAllTheText_WhenDownArrowFollowsTypingAtOnce`
- [x] In a multi tree select, Enter or Space checks or unchecks the focused item and the tree stays open; Escape closes it and returns focus to the field. `TreeSelectTests.MultiTreeSelect_ShouldCheckFromTheKeyboardAndStayOpen_WhenEnterOrSpaceIsPressed`
- [x] In a multi tree select, Down Arrow in the filter box moves to the first match, which Space then checks. `TreeSelectTests.MultiTreeSelect_ShouldMoveToTheFirstMatchAndCheckIt_WhenDownArrowThenSpaceIsPressed`
- [x] Down Arrow or Alt+Down on the closed field opens it, as on any combobox; Enter and Space open it too. A read-only field leaves the key to the page. `TreeSelectTests.TreeSelect_ShouldOpen_WhenDownOrAltDownIsPressedOnTheField`, `TreeSelectTests.TreeSelect_ShouldLeaveDownArrowToThePage_WhenReadOnly`

## Pointer

- [x] Pressing the box outside its trigger, such as its padding or a start icon, focuses the trigger without opening it, as a text field's box focuses its input, unless it lands on a button or another control. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsPressed`, `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsStartIconIsPressed`
- [x] A click on an item chooses it and shows its text in the field. `TbTreeSelectTests.Choose_ShouldSetTheValueAndShowItsText_WhenAnItemIsClicked`
- [x] A click on the item already chosen closes the tree without reporting a change. `TbTreeSelectTests.Choose_ShouldCloseTheTreeWithoutRaisingAChange_WhenTheChosenItemIsClickedAgain`
- [x] An item that can't be chosen, such as a region, opens and closes but isn't chosen. `TbTreeSelectTests.Activate_ShouldLeaveTheValue_WhenTheItemCantBeChosen`
- [x] Typing in the filter box keeps the items that match, ignoring case and accents, and the items they sit under. `TbTreeSelectTests.Filter_ShouldKeepTheMatchingItemsAndTheirParents_WhenTyped`, `TbTreeSelectTests.Filter_ShouldIgnoreAccents_WhenTyped`
- [x] The filter finds an item by its `ItemKeywords` as well as by its text, and doesn't show or read them. `TbTreeSelectTests.Filter_ShouldFindAnItemByItsKeywords_WhenTyped`
- [x] A render that changes nothing keeps the filter and the field's index of items, so the tree isn't laid out or walked again; `RefreshAsync` reads items changed in place. `TbTreeSelectTests.Filter_ShouldKeepItsFilter_WhenTheFieldRendersAgain`, `TbTreeSelectTests.Render_ShouldNotWalkTheTreeAgain_WhenTheItemsAreTheSame`, `TbTreeSelectTests.Render_ShouldShowTheNewItemsText_WhenGivenANewItemsCollection`, `TbTreeSelectTests.RefreshAsync_ShouldShowAnItemChangedInPlace_WhenCalled`
- [x] A filter that matches a heading keeps the items under it, so a region's name finds its trails. `TbTreeSelectTests.Filter_ShouldKeepTheItemsUnderAMatchingHeading_WhenTyped`
- [x] As the filter changes how many of the loaded items match, the new count is read out, such as "Results: 3". `TbTreeSelectTests.Filter_ShouldAnnounceHowManyItemsMatch_WhenTheNumberChanges`, `TbTreeSelectTests.Filter_ShouldCountALoadedItemOnce_WhenItsParentHoldsItToo`
- [x] A filter that matches nothing shows and announces "No matches", once until something matches again. `TbTreeSelectTests.Filter_ShouldShowAndAnnounceThatNothingMatches_WhenNoItemDoes`, `TbTreeSelectTests.Filter_ShouldAnnounceNothingMatchesOnce_WhenTheUserKeepsTypingWithoutAMatch`
- [x] `Labels` words the filter box, the count of matches, the no-match message, the clear button, the count of checked items the field doesn't name, the limit message, and the tree's own text. `TbTreeSelectTests.Labels_ShouldWordTheFilterItsResultsAndClear_WhenGiven`, `TbTreeSelectTests.Labels_ShouldReachTheTree_WhenGivenTreeLabels`, `TbMultiTreeSelectTests.Render_ShouldNameUpToMaxShownItemsAndCountTheRest_WhenGivenMaxShown`, `TbMultiTreeSelectTests.MaxSelected_ShouldSayTheAppsWords_WhenGivenLimitReached`
- [x] In a multi tree select, a click on a row checks it and the items inside it; the value lists them in tree order, the field shows their text, and the tree stays open. `TbMultiTreeSelectTests.Click_ShouldCheckTheItemAndAddItToTheValue_WhenARowIsClicked`, `TreeSelectTests.MultiTreeSelect_ShouldCheckAParentsItemsAndShowTheirText_WhenItsRowIsClicked`
- [x] With `MaxSelected`, an item whose check would pass the limit, counting the items inside it and any parent it would complete, as long as they're part of the value, is disabled until another is unchecked; with `CascadeChecks` off, only the row counts. A parent shown checked stays enabled, so it can be unchecked, even when the value left its key out. `TbMultiTreeSelectTests.MaxSelected_ShouldLeaveACompleteParentOn_WhenTheValueCameFromOutside`, `TbMultiTreeSelectTests.MaxSelected_ShouldCountTheItemsACheckBrings_WhenChecksCascade`, `TbMultiTreeSelectTests.MaxSelected_ShouldTurnTheItemsBackOn_WhenAnItemIsUnchecked`, `TbMultiTreeSelectTests.MaxSelected_ShouldCountOnlyTheRowClicked_WhenCascadeChecksIsOff`
- [x] With `MaxSelected` and `LoadChildren`, a heading checked before its items load is unchecked again, and the limit read out, if they don't all fit, and a parent above items that load is disabled once checking it would pass the limit. `TbMultiTreeSelectTests.MaxSelected_ShouldUncheckAHeading_WhenTheItemsThatLoadInsideItDontFit`, `TbMultiTreeSelectTests.MaxSelected_ShouldTurnOffAParent_WhenItemsLoadInsideItThatWouldPassTheLimit`
- [x] With a `TelemetryName`, a `LoadChildren` that throws is counted, traced and logged under the tree select's name, not as a tree view. `LoadFailureTests.TreeSelect_ShouldLogAWarningAndCountTheFailureUnderItsName_WhenLoadingChildrenThrows`
- [x] A `LoadChildren` that throws raises `OnLoadFailed`, and a row in the tree offers to try again. `LoadFailureTests.TreeSelect_ShouldTellTheApp_WhenLoadingChildrenThrows`
- [x] A smart paste skips an item that would pass `MaxSelected`, and still takes later ones that fit. `TbSmartPasteTests.PasteAsync_ShouldLeaveOutAStopThatWouldPassTheLimit_WhenATreeHasMaxSelected`
- [x] `ItemAttributes` adds attributes to an item's row. `TbTreeSelectTests.ItemAttributes_ShouldGoOnTheItemsRow_WhenGiven`
- [x] With `CascadeChecks` off, a click checks only the row clicked. `TbMultiTreeSelectTests.Check_ShouldCheckOnlyTheRowClicked_WhenCascadeChecksIsOff`
- [x] When `ItemSelectable` leaves out a heading, its checkbox still checks the items inside it, but the heading isn't part of the value; with `CascadeChecks` off it has no checkbox, as its check would reach nothing. `TbMultiTreeSelectTests.Check_ShouldLeaveAHeadingOutOfTheValue_WhenItemSelectableExcludesIt`, `TbMultiTreeSelectTests.Check_ShouldOfferNoCheckOnAHeading_WhenItemSelectableExcludesItAndCascadeChecksIsOff`
- [x] A heading above another heading checks everything inside it and unchecks it all on a second click, and a checked heading checks the items that load inside it later. `TbMultiTreeSelectTests.Check_ShouldUncheckEverythingInside_WhenAHeadingAboveAnotherIsClickedTwice`, `TbMultiTreeSelectTests.Check_ShouldReachItemsThatLoadLater_WhenAHeadingAboveThemIsChecked`
- [x] A checked heading unchecks on the first click when the value came from outside. `TbMultiTreeSelectTests.Check_ShouldUncheckANestedHeadingOnTheFirstClick_WhenTheValueCameFromOutside`
- [x] When `ItemSelectable` leaves out a heading that holds nothing, it has no checkbox. `TbMultiTreeSelectTests.Check_ShouldOfferNoCheckOnAHeading_WhenItemSelectableExcludesItAndItHoldsNothing`
- [x] With `ChildrenSelector`, `HasChildren` makes a heading with no items openable; when `ItemSelectable` leaves it out, it has no checkbox, as its check would reach nothing. A branch that loads no items becomes a plain item. `TbMultiTreeSelectTests.Check_ShouldOfferNoCheckOnAnEmptyHeading_WhenHasChildrenNamesItAParent`, `TreeReorderTests.Toggle_ShouldTurnTheRowIntoALeaf_WhenItsChildrenLoadEmpty`
- [x] A form's reset clears a heading's check, even one that hadn't changed the value. `TbMultiTreeSelectTests.Reset_ShouldUncheckAHeadingWhoseItemsHaventLoaded_WhenTheFormResets`
- [x] Closing the tree without a choice clears the filter. `TbTreeSelectTests.Filter_ShouldStartAfresh_WhenTheTreeClosesWithoutAChoice`
- [x] With `Clearable`, a button beside the field clears the choice and goes away with it; a disabled or read-only field has none. `TbTreeSelectTests.Clear_ShouldEmptyTheValueAndRemoveTheButton_WhenClearableAndClicked`, `TbTreeSelectTests.Render_ShouldOfferNoClearButton_WhenThereIsNothingToClearOrItCantChange`, `TbMultiTreeSelectTests.Clear_ShouldUncheckEveryRow_WhenClearableAndClicked`, `TbMultiTreeSelectTests.Clear_ShouldUncheckAHeadingWhoseItemsHaventLoaded_WhenTheValueWasEmptyBefore`
- [x] `@bind-Open` opens and closes the tree from code and reports each open and close by the user, including a choice that closes it; a disabled or read-only field stays closed and reports `false` back to the parent. `TbTreeSelectTests.Open_ShouldOpenTheTree_WhenTheParentSetsIt`, `TbTreeSelectTests.Open_ShouldCloseTheTreeAndItsFilter_WhenTheParentClearsIt`, `TbTreeSelectTests.Open_ShouldStayClosedAndSaySo_WhenTheFieldCantChange`, `TbTreeSelectTests.OpenChanged_ShouldReportEachToggle_WhenTheUserOpensAndChooses`
- [x] The tree opens 4px from the field's box, level with its start in either text direction, as a select's list does. `FieldSizeTests.Popup_ShouldOpenUnderTheFieldsBoxLevelWithItsStart_WhenOpened`
- [x] At every `Size`, the field's height, text, chevron and padding match a select's. `FieldSizeTests.TreeSelect_ShouldLookLikeASelect_WhenTheyHaveTheSameSize`, `FieldSizeTests.Box_ShouldKeepATextFieldsHeight_WhenItHoldsNoChipsOrOneRow`
- [x] With `Virtualize`, a tree of thousands of rows opens at the chosen one with only the rows near it drawn, and the keys and the filter reach the others. `TreeVirtualizeTests.TreeSelect_ShouldOpenAtItsChoiceAndReachTheOthers_WhenItsTreeIsVirtualized`, `TbTreeSelectTests.Virtualize_ShouldReachTheTree_WhenSet`

## Touch

- [x] The button fills the field's box, and the tree's rows are the same size as a tree view's. `trailblazor.css`
- [x] The filter box stays at the top of the popup while the tree scrolls under it. `TreeVirtualizeTests.TreeSelect_ShouldOpenAtItsChoiceAndReachTheOthers_WhenItsTreeIsVirtualized`
- [x] The tree's rows stand off the popup's edges, as a select's options do. `TreeSelectTests.TreeSelect_ShouldSetItsRowsOffThePopupsEdges_WhenOpened`

## Focus

- [x] The tree isn't drawn until the field is first pointed at or focused, or opens, so a closed field costs little; the chosen item's text shows all the same. On a static or prerendered page it's drawn with the page. `PopupContentTests.Popup_ShouldDrawItsCalendarOrTreeOnce_WhenItsButtonIsFirstFocused`, `PopupContentTests.Popup_ShouldDrawItsCalendarOrTree_WhenItsButtonIsPointedAt`, `PopupContentTests.Popup_ShouldDrawItsCalendarOrTree_WhenTheAppOpensIt`, `PopupContentTests.Popup_ShouldDrawItsTree_WhenThePageIsStaticOrPrerendered`, `PopupContentTests.TreeSelect_ShouldShowTheChosenItemsText_WhenItsTreeHasntBeenDrawn`
- [x] On a slow link, a popup that opens before its tree is drawn stays hidden until it is, then shows and takes focus; Escape or tabbing on in the meantime closes it for good, also when the Tab comes as the popup opens or goes past the page's last control. `SlowLinkTests.Popup_ShouldShowAndTakeKeysOnceItsContentIsDrawn_WhenItsButtonIsFirstUsed`, `SlowLinkTests.Popup_ShouldStayClosed_WhenEscapeClosesItBeforeItsContentIsDrawn`, `SlowLinkTests.Popup_ShouldCloseAndLeaveFocusAlone_WhenTheUserTabsOnBeforeItsContentIsDrawn`, `SlowLinkTests.Popup_ShouldCloseAndLeaveFocusAlone_WhenTheTabComesAsItOpens`, `SlowLinkTests.Popup_ShouldClose_WhenTabLeavesThePageBeforeItsContentIsDrawn`
- [x] A control outside the tree that takes focus after the tree starts to close keeps it, as with a popover. `popover.js`
- [x] Clicking the label opens the tree, as a click on the field's button does. `TbTreeSelectTests.Render_ShouldNameTheButtonByItsLabelAndChoice_WhenShown`
- [x] A read-only field stays focusable and shows its choice, but opens nothing; a disabled one can't be focused. `TbTreeSelectTests.Render_ShouldShowAFocusableButtonThatOpensNothing_WhenReadOnly`, `TbTreeSelectTests.Render_ShouldDisableTheButton_WhenDisabled`
- [x] `Start` and `End` content sit in the box before and after the trigger, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`

## Screen readers

- [x] A read-only field stays a combobox and is heard as read only, and as required or invalid when it is. `TbTreeSelectTests.Render_ShouldStayAComboboxThatSaysItIsReadOnly_WhenReadOnly`
- [x] The combobox is named by the label and the chosen item's text, and says it opens a dialog. `TbTreeSelectTests.Render_ShouldNameTheButtonByItsLabelAndChoice_WhenShown`
- [x] A chosen item from a branch that loaded when opened keeps its text in the field. `TbTreeSelectTests.Choose_ShouldShowTheItemsText_WhenItsBranchWasLoaded`
- [x] A value whose item hasn't loaded still shows a name, from `UnmatchedText`. `TbTreeSelectTests.Render_ShouldAskForTheText_WhenTheValuesItemIsntLoaded`
- [x] A key type's default, such as 0 for an `int`, counts as nothing chosen and shows the placeholder. `TbTreeSelectTests.Render_ShouldShowThePlaceholder_WhenAnIntKeyHoldsItsDefault`
- [x] With a nullable key, such as an `int?`, clearing gives null, which `[Required]` refuses, and a key of 0 can be chosen. `TbTreeSelectTests.Clear_ShouldGiveNullAndFailRequired_WhenTheKeyIsANullableInt`, `TbTreeSelectTests.Clear_ShouldGiveNullAndFailRequired_WhenTheKeyIsANullableGuid`
- [x] An item whose key is null is refused with a message that names `KeySelector`. `TbTreeSelectTests.Render_ShouldSayEveryItemNeedsAKey_WhenKeySelectorGivesNull`
- [x] Reaching `MaxSelected` is read out, such as "You can choose up to 3.", and the items past it are heard as unavailable. `TbMultiTreeSelectTests.MaxSelected_ShouldTurnOffTheItemsThatWouldPassItAndSayIt_WhenTheLimitIsReached`
- [x] A multi tree select's field shows the checked items' text, separated by commas, or the placeholder when none is checked. `TbMultiTreeSelectTests.Render_ShouldShowTheCheckedItemsTextOrThePlaceholder_WhenGivenAValue`
- [x] Past `MaxShown` items (three unless set), the field counts the rest, so its accessible name stays short. `TbMultiTreeSelectTests.Render_ShouldNameUpToMaxShownItemsAndCountTheRest_WhenGivenMaxShown`, `TbMultiTreeSelectTests.Render_ShouldNameThreeItemsAndCountTheRest_WhenMaxShownIsLeftAlone`
- [x] A required field with nothing chosen leaves the form invalid. `TbTreeSelectTests.Form_ShouldBeInvalid_WhenARequiredTreeSelectIsEmpty`
- [x] The field is a `combobox`, so screen readers hear a required one as required, and the label names its popup. `TbTreeSelectTests.Render_ShouldBeARequiredComboboxWhoseLabelNamesThePopup_WhenRequired`, `TreeSelectTests.TreeSelect_ShouldChooseFromTheKeyboardAndReturnToTheField_WhenOpened`
- [x] Down Arrow in the filter box has its default prevented as it moves into the tree. `TreeSelectTests.Filter_ShouldMoveToTheFirstMatch_WhenDownArrowIsPressed`
- [x] In forced colors, the open tree has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`

## Testing helpers

- [x] The tree's popover counts each open and close in `data-open-commits` once the app's `OpenChanged` has finished, and Playwright's `OpenAsync` and `CloseAsync` wait for it, as `ChooseAsync`, `CheckAsync`, `UncheckAsync`, `FilterAsync` and `OptionAsync` do when they open the tree. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`
- [x] The bUnit helper opens and closes the tree as the Playwright one does, raising `OpenChanged`, and both clear a `Clearable` field with its button. `HelperReadTests.TreeSelect_ShouldOpenCloseAndClear_WhenTheHelperIsUsed`, `HelperReadTests.TreeSelect_ShouldOpenTheTree_WhenItsItemsAreReadFilteredOrChecked`, `HelperReadTests.Fields_ShouldClearAndTakeTextTheyCantRead_WhenTheHelpersAreUsed`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- Typing into the field itself to filter, as a combobox does: the tree takes its own keys, including type-ahead, so the filter box sits in the popup instead.
