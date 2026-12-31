# Transfer list

Pattern: [Listbox](https://www.w3.org/WAI/ARIA/apg/patterns/listbox/), two of them with buttons between

Familiar apps: the "Customize toolbar" and "Choose columns" dialogs in desktop apps

## Keyboard

- [x] In either list, the arrows move through the items and Space marks the active one, as in a multiple list box. `TransferListTests.TransferList_ShouldMoveTheMarkedItem_WhenItsMarkedAndMovedWithTheKeys`
- [x] Tab goes from a list to its move buttons, and Enter on a button moves the marked items. `TransferListTests.TransferList_ShouldMoveTheMarkedItem_WhenItsMarkedAndMovedWithTheKeys`
- [x] A move button with nothing to move is turned off but stays in the tab order. `TbTransferListTests.Render_ShouldListTheItemsNotChosenAndTheChosenOnes_WhenGivenAValue`
- [x] With `Reorderable`, Alt+Up and Alt+Down in the chosen list move the marked items, or the active one while none is marked, one place. An item marked that way gives way to the next one the keys are pressed on, until the user marks or unmarks an item. Focus and the active item stay, and the list scrolls to keep the active item in view. `TransferListTests.ChosenList_ShouldMoveTheActiveItem_WhenAltAndAnArrowArePressed`, `TransferListTests.ChosenList_ShouldMoveTheMarkedItems_WhenTheUserMarkedThem`, `TransferListTests.ChosenList_ShouldMoveTheMarkedItems_WhenTheUserAddedToTheKeysOwnMark`, `TransferListTests.ChosenList_ShouldKeepTheActiveItemInView_WhenItMovesPastTheEdge`

## Pointer

- [x] Side by side, the two lists start level whatever their heights, and the move buttons sit halfway down the taller one. `TransferListTests.TransferList_ShouldLineItsListsUpAtTheTop_WhenOneIsShorterThanTheOther`
- [x] Clicking items marks them, and a move button moves them; the chosen items keep the order of `Items`. `TbTransferListTests.MoveAsync_ShouldMoveTheMarkedItemsKeepingTheItemsOrderAndSaySo_WhenCalled`, `TransferListTests.MoveAsync_ShouldMoveTheItemsAndWaitForThem_WhenCalled`
- [x] Moving every item moves only the ones a filter shows. `TransferListTests.TransferList_ShouldMoveOnlyTheItemsShown_WhenTheListIsFilteredAndAllAreMoved`, `TbTransferListTests.MoveAll_ShouldMoveOnlyTheItemsTheFilterShows_WhenTheListIsFiltered`
- [x] A filter keeps the items whose text contains what's typed, ignoring case and accents, and those with a matching word in their `ItemKeywords`, each in its place. `TbTransferListTests.Filter_ShouldIgnoreAccents_WhenTyped`, `TbTransferListTests.Filter_ShouldFindAnItemByItsKeywordsInItsPlace_WhenGivenItemKeywords`
- [x] Double-clicking an item moves it to the other list, unless the transfer list is read-only; like any move, it clears the marks, and the moved item doesn't stay the active option in the list it left. `TbTransferListTests.Option_ShouldMoveToTheOtherList_WhenDoubleClicked`, `TransferListTests.Option_ShouldMoveToTheOtherList_WhenDoubleClicked`, `TbTransferListTests.Option_ShouldStayInItsList_WhenDoubleClickedInAReadOnlyList`, `TransferListTests.List_ShouldHaveNoActiveOption_WhenItsLastItemIsDoubleClickedAway`
- [x] With `Reorderable`, Move up and Move down make each marked item change places with the one shown beside it. Items marked next to each other move together, those already at that end stay, and an item a filter hides keeps its place. `TbTransferListTests.Reorder_ShouldMoveEachMarkedItemPastItsNeighbor_WhenGivenMarks`, `TbTransferListTests.Reorder_ShouldLeaveHiddenItemsInPlace_WhenTheListIsFiltered`, `TransferListTests.MoveUpAsync_ShouldMoveOnlyTheItemsNamedAndWaitForThem_WhenCalled`
- [x] With `Reorderable`, the chosen list shows the order of `Value`, and an item moved to it goes to its end, even one that was chosen before. `TbTransferListTests.MoveAsync_ShouldPutItemsAtTheEnd_WhenReorderable`, `TbTransferListTests.Value_ShouldShowInItsOwnOrder_WhenTheAppReordersIt`
- [x] Its label and helper text are the size of a text field's. `FieldSizeTests.HelperText_ShouldMatchATextFields_WhenTheFieldHasARootOfItsOwn`
- [x] An item that `ItemDisabled` keeps in its list stays there on a double-click, a move button, Move all and a smart paste, even when it was marked before the app turned it off, and Move all is off when every item is kept. `TbTransferListTests.Item_ShouldStayInItsListWithItsReason_WhenItIsDisabled`, `TbTransferListTests.MoveAll_ShouldLeaveTheDisabledItemsBehind_WhenBothListsHaveOne`, `TbTransferListTests.MoveAll_ShouldBeOff_WhenEveryItemOfTheListIsDisabled`, `TbTransferListTests.Move_ShouldLeaveAMarkedItemBehind_WhenTheAppTurnsItOffAfterItWasMarked`, `TbSmartPasteTests.PasteAsync_ShouldLeaveATransferListsDisabledItemsWhereTheyAre_WhenTheTextNamesThem`
- [x] With `Virtualize`, each list draws only the items in view, and a move, a double-click, Alt+Up and the filter boxes still reach every item. An item keeps its place as the active one while others come and go. `ListBoxVirtualTests.TransferList_ShouldMoveItemsOutOfThePage_WhenVirtualized`, `TbTransferListTests.Move_ShouldMatchItemsThroughTheComparer_WhenVirtualized`, `TbTransferListTests.Options_ShouldKeepTheirIds_WhenOthersMoveAway`

## Touch

- [x] A tap marks an item and a tap on a button moves it, through the same click events. `TbTransferList.razor`

## Focus

- [x] After a move, focus stays on the button that made it, though that button is now turned off. `TransferListTests.TransferList_ShouldMoveTheMarkedItem_WhenItsMarkedAndMovedWithTheKeys`
- [x] After Move up or Move down, the items stay marked and focus stays on the button, even once the items reach that end and it turns off. `TransferListTests.MoveUp_ShouldKeepFocusAndTheMark_WhenTheItemReachesTheTop`

## Screen readers

- [x] With `Info`, the group is named by its label alone, not by the info button too. `FieldInfoTests.TransferList_ShouldBeNamedByItsLabelAlone_WhenGivenInfo`
- [x] A required transfer list is described as "required", since a group can't carry `aria-required`. `TbTransferListTests.Render_ShouldDescribeTheListAsRequiredAndStillBeFoundByItsLabel_WhenRequired`
- [x] The lists are named by their titles and the buttons by what they do and where to, such as "Move to Chosen". `TbTransferListTests.Render_ShouldListTheItemsNotChosenAndTheChosenOnes_WhenGivenAValue`
- [x] `Labels` replaces the titles, an empty list's text, the filter boxes' labels, the move buttons' names and the announcements after a move. `TbTransferListTests.Labels_ShouldWordTheTitlesFiltersMovesAndAnnouncement_WhenGiven`
- [x] A move is read out with how many items moved and to which list. `TbTransferListTests.MoveAsync_ShouldMoveTheMarkedItemsKeepingTheItemsOrderAndSaySo_WhenCalled`
- [x] After Move up or Move down, each item that moved is read out with its new position. `TbTransferListTests.Reorder_ShouldSayWhereEachItemIsNow_WhenSeveralMove`
- [x] An item drawn by an `ItemTemplate` is still named by its text. `TbTransferListTests.Options_ShouldShowTheTemplateAndKeepTheTextAsTheirName_WhenItemTemplateIsSet`

## States

- [x] Right to left, the lists swap sides and the move arrows turn around to point at their lists. `TransferListTests.TransferList_ShouldTurnItsArrowsAround_WhenTheTextIsRightToLeft`
- [x] Move up and Move down sit beside the chosen list, or below it once the lists stack, still pointing up and down. `TransferListTests.OrderButtons_ShouldSitBesideOrBelowTheChosenList_WhenTheWidthChanges`
- [x] Disabled or read-only, no button moves anything. `TbTransferListTests.Render_ShouldOfferNoMoves_WhenDisabledOrReadOnly`
- [x] With `Reorderable`, a new order alone makes the form unsaved, until the items are back in the saved order. `TbTransferListTests.Reorder_ShouldLeaveTheFormUnsaved_WhenOnlyTheOrderChanges`
- [x] A chosen item loaded again matches its item through `Comparer`. `TbTransferListTests.Value_ShouldMatchItsItems_WhenTheComparerSaysTheyAreTheSame`
- [x] In forced colors, a selected option's box takes the system's highlight. `TransferListTests.SelectedOption_ShouldFillItsBoxWithTheHighlight_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, each move counts `move`, in place of `change`, and each Move up or Move down counts `reorder`. `TelemetryNameTests.TransferList_ShouldCountEachMoveButNotTheItems_WhenItHasATelemetryName`
