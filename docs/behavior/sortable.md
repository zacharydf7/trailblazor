# Sortable

Pattern: none for reordering; each handle is a [menu button](https://www.w3.org/WAI/ARIA/apg/patterns/menu-button/) whose arrow keys also move its item

Familiar apps: Trello's lists, Jira's backlog, a mail app's filter rules

## Keyboard

- [x] In a column, Up and Down on a handle move the item one place. `SortableTests.Keys_ShouldMoveTheItemAndKeepFocusOnItsHandle_WhenPressedOnTheHandle`
- [x] Home and End on a handle move the item to the start and the end. `TbSortableTests.Keys_ShouldMoveTheItemAndSaySo_WhenPressedOnItsHandle`
- [x] A move key at the end of the list does nothing and says nothing. `ItemMover.cs`
- [x] Keys pressed quickly in a row each move the same item, before the last move shows. `TbSortableTests.Keys_ShouldMoveTheItemTheyWerePressedOn_WhenTheyArriveBeforeTheLastMoveShows`
- [x] Of items that are equal, such as two blank strings, a move key moves the one it was pressed on, and focus goes with it. `TbSortableTests.Keys_ShouldMoveTheItemPressedAndFocusIt_WhenTwoItemsAreEqual`
- [x] A move key pressed while an async `CanMove` or `OnMove` runs is ignored, and a move isn't made when the list changes, shrinks or is replaced while `CanMove` runs and the move no longer fits it. `TbSortableTests.Keys_ShouldAskAndMoveOnce_WhenPressedAgainWhileCanMoveRuns`, `TbSortableTests.Keys_ShouldLeaveTheList_WhenItChangesWhileCanMoveRuns`, `TbSortableTests.Keys_ShouldLeaveTheList_WhenItsEndIsRemovedWhileCanMoveRuns`, `TbSortableTests.Keys_ShouldLeaveTheList_WhenTheParentReplacesItWhileCanMoveRuns`
- [x] Up and Down with Alt, Ctrl, Shift or Cmd leave a handle's menu closed, as its other move keys do. `SortableTests.Keys_ShouldLeaveTheHandlesMenuClosed_WhenUpOrDownIsPressedWithAModifier`
- [x] A refused move leaves the order and reads out why. `ItemMover.cs`
- [x] Enter or Space on a handle opens its menu of moves, for screen readers that keep the arrow keys. `MoveHandle.cs`
- [x] A list inside an item moves only its own items. `SortableTests.Keys_ShouldMoveOnlyTheInnerItem_WhenPressedOnAListInsideAGridRow`
- [x] A disabled list's handles are off and no key moves anything. `TbSortableTests.Moves_ShouldBeIgnored_WhenDisabled`
- [x] In a column with a `Group`, Left and Right on a handle move the item to the same place in the previous or next list, or to the end of a shorter one, and focus follows it; at the first or last list they do nothing. `SortableBoardTests.Keys_ShouldMoveTheItemToTheListBesideAndKeepFocusOnItsHandle_WhenLeftOrRightIsPressed`
- [x] In a column in right-to-left text, Left moves the item to the next list and Right to the one before. `SortableBoardTests.Keys_ShouldMoveTheItemTheOtherWay_WhenThePageIsRightToLeft`
- [x] In a `Row`, Left and Right on a handle move the item one place in reading order, and focus stays on the handle; Up and Down don't move it within the list. `SortableRowTests.Keys_ShouldMoveTheItemInReadingOrderAndKeepFocus_WhenLeftOrRightIsPressedInARow`
- [x] In a `Row`, the menu's Move up and Move down move the item one place back or on in reading order, and `Labels` can reword them. `MoveHandle.cs`
- [x] In a `Row` in right-to-left text, Left moves the item one place on and Right one place back. `SortableRowTests.Keys_ShouldMoveTheItemTheOtherWay_WhenLeftOrRightIsPressedInARightToLeftRow`
- [x] In a `Row` with a `Group`, Up and Down move the item to the same place in the previous or next list, or to the end of a shorter one, and focus follows it; at the first or last list they do nothing and leave the menu closed. Right-to-left text doesn't swap them. `SortableRowTests.Keys_ShouldMoveTheItemToTheListAboveOrBelow_WhenUpOrDownIsPressedInARowOfAGroup`, `SortableRowTests.Keys_ShouldKeepUpAndDownUnswapped_WhenARowOfAGroupIsRightToLeft`
- [x] In a `Row`, the handle's description names Left and Right for moves within the list, and with a `Group` Up and Down for moves to the other lists. `TbSortableTests.Render_ShouldDescribeLeftAndRightAsTheMoveKeys_WhenTheListIsARow`, `TbSortableGroupTests.Render_ShouldDescribeTheKeysToTheOtherLists_WhenGivenTheListsLayout`
- [x] The handle's menu offers each other list of the group, and choosing one moves the item to the end of that list. `TbSortableGroupTests.Menu_ShouldOfferEachOtherListAndMoveTheItemToItsEnd_WhenOneIsChosen`
- [x] The list an item goes to answers `CanMove`, and a disabled list takes nothing. `TbSortableGroupTests.Drop_ShouldAskTheListItGoesToAndSayWhy_WhenThatListRefuses`, `TbSortableGroupTests.Drop_ShouldBeRefused_WhenTheListItGoesToIsDisabled`
- [x] A data grid whose `MoveGroup` is the list's `Group` is one of the group's lists: the handle's menu offers it, Left and Right reach it, a drag drops into it, and its `CanMove` and `OnMove` answer for moves into it. `TbDataGridMoveGroupTests.TransferRow_ShouldAskAndTellOnlyTheListItGoesTo_WhenEachListHasItsOwnHandlers`, `TbDataGridMoveGroupTests.CanMove_ShouldBeAskedOnTheGridTheItemGoesToAndRefuseWithItsReason_WhenThatGridRefuses`, `TbDataGridMoveGroupTests.DropList_ShouldMoveTheItemIntoTheGridAndDrawItsRow_WhenDroppedFromTheSortableList`, `TbDataGridMoveGroupTests.Menu_ShouldOfferAGrid_WhenItJoinsTheGroupAfterTheListRendered`, `MoveGroupTests.Keys_ShouldMoveTheItemIntoTheGridBesideAndKeepFocusOnItsHandle_WhenRightIsPressed`
- [x] A Kanban board whose `MoveGroup` is the list's `Group` puts each open column in the group: the handle's menu offers each by its title, Right from a list before the board reaches its first column and Left there comes back, a drag drops into a column, and the board's `CanMove` and `OnMove` answer for moves into it. `TbKanbanMoveGroupTests.MoveToList_ShouldMoveTheItemIntoTheColumnAndRaiseTheBoardsOnMove_WhenChosenFromTheListsMenu`, `TbKanbanMoveGroupTests.Move_ShouldAskAndTellOnlyTheListItGoesTo_WhenEachListHasItsOwnHandlers`, `TbKanbanMoveGroupTests.Menu_ShouldOfferTheOtherListsAndTheBoardsOpenColumnsInOrder_WhenTheyShareAGroup`, `KanbanMoveGroupTests.Keys_ShouldMoveAnItemOntoTheBoardAndBackWithFocus_WhenRightAndLeftArePressedOnItsHandle`, `KanbanMoveGroupTests.Handle_ShouldDropAnItemBeforeTheCardItIsOver_WhenDraggedFromTheBacklog`
- [x] A tree view whose `MoveGroup` is the list's `Group` is one list of the group: the handle's menu offers it by its `AriaLabel`, a drag lands before, into or after the row under the pointer, and the tree's `CanMove` and `OnMove` answer for moves into it, while the list's answer for the tree's rows that come in. `TbTreeViewMoveGroupTests.DragToList_ShouldMoveAnItemFromTheSortableListBeforeTheTreesRow_WhenDroppedOnItsTopEdge`, `TbTreeViewMoveGroupTests.MoveToList_ShouldMoveTheRowToTheEndOfTheSortableList_WhenChosenFromItsMenu`, `TbTreeViewMoveGroupTests.Move_ShouldAskAndTellOnlyTheListItGoesTo_WhenEachListHasItsOwnHandlers`, `TreeMoveGroupTests.Handle_ShouldShowWhyInTheTreeAndLeaveBoth_WhenTheTreeRefuses`, `TbTreeViewMoveGroupTests.Menu_ShouldOfferEachOtherListAfterTheTreesOwnMoves_WhenTheTreeHasAMoveGroup`, `TreeMoveGroupTests.Handle_ShouldMoveTheGridsRowIntoTheTreesRow_WhenDroppedOnItsMiddle`
- [x] A drop zone whose `MoveGroup` is the list's `Group` takes items: the handle's menu offers it by its `Label`, a drag drops anywhere on it, and its `Accepts` and `OnMove` answer for moves into it. `TbDropZoneTests.Menu_ShouldOfferTheZoneByItsLabelAndMoveTheItemIntoIt_WhenChosen`, `DropZoneTests.Handle_ShouldRaiseOnMoveAndShowTheItemInTheZone_WhenDraggedOntoIt`
- [x] Left and Right on a handle pass over a tree view or drop zone of the group and reach the next sortable list or grid; the handle's menu reaches the tree or zone. `TreeMoveGroupTests.Keys_ShouldPassOverTheTreeToTheGrid_WhenLeftIsPressedOnTheListsHandle`, `DropZoneTests.Keys_ShouldPassOverTheZones_WhenRightIsPressedOnAListsHandle`

## Pointer

- [x] Dragging a handle a few pixels starts a drag, and a line marks where the item will land. `SortableTests.Handle_ShouldMoveTheItemAfterTheOneItIsDroppedOn_WhenDraggedPastItsMiddle`
- [x] `Row` and `Wrap` add `tb-sortable--row` and `tb-sortable--wrap` to the root and `data-row` and `data-wrap` to the list. `TbSortableTests.Render_ShouldMarkTheRootAndListWithTheLayout_WhenGivenRowOrWrap`
- [x] In a `Row`, a drop over the half of an item that comes first in reading order lands before that item, and the line stands at its start edge: the left edge, or the right edge in right-to-left text. `SortableRowTests.Handle_ShouldMarkTheItemsStartEdgeAndMoveBeforeIt_WhenDroppedOnItsLeftHalfInARow`, `SortableRowTests.Handle_ShouldMarkTheItemsRightEdgeAndMoveBeforeIt_WhenDroppedOnItsRightHalfInARightToLeftRow`
- [x] In a `Row` or with `Wrap`, the pointer anywhere over the list, or over another list of its group laid out so, points to the nearest item, in a gap between items or past the end of a short line, and on another line too. `SortableRowTests.Handle_ShouldPointToTheNearestItem_WhenDroppedInTheGapBetweenTwoItemsOfARow`, `SortableRowTests.Handle_ShouldPointToTheNearestItemOnAnyLine_WhenDraggedOverAWrappingList`, `SortableRowTests.Handle_ShouldPointToTheNearestItemOfTheOtherRow_WhenDroppedInAGapOfAnotherListOfItsGroup`
- [x] `Wrap` without `Row` wraps a column into more columns when its root has a fixed height (a `block-size`, not only a maximum). `SortableRowTests.Helpers_ShouldDropInTheTargetsColumn_WhenTheListWrapsIntoColumns`
- [x] A refused drop's reason shows just under the refused item, in the top layer, so a box around the list that scrolls or clips what overflows doesn't hide it. `SortableRowTests.RefusedDrop_ShouldShowItsReasonUnderTheItemInTheTopLayer_WhenTheRowsBoxClipsWhatOverflows`
- [x] In a `Row` or with `Wrap`, each item shows its edge, since items side by side don't line up as a column's do. `trailblazor.css`
- [x] A place the item may not go shows why, and a drop there changes nothing. `SortableTests.Handle_ShouldShowWhyAndLeaveTheOrder_WhenDraggedWhereTheItemMayNotGo`
- [x] Letting go outside the list changes nothing. `sortable.js`
- [x] Dragged over another list of its group, the item lands before or after the item under the pointer, or at the nearest gap between that list's items; a line marks the spot, or an outline marks the list when it's empty. `SortableBoardTests.Handle_ShouldMoveTheItemIntoAnotherListBeforeTheItemDroppedOn_WhenDraggedThere`, `SortableBoardTests.Handle_ShouldMoveTheItemIntoAnEmptyList_WhenDraggedOntoIt`
- [x] An empty list that shares a group keeps room for one item and has a dashed outline, and an item dropped on its `EmptyContent` goes into the list. `SortableTests.List_ShouldShowWhereToDropAndTakeAnItemOnItsEmptyContent_WhenItHasNoItems`, `trailblazor.css`
- [x] An empty list, in a group or not, shows its `EmptyContent`, which has no handle and goes away once the list has an item. It has the list's whole width, in a row too, so an empty state in it is centered, and text with a link or bold words reads as one sentence. `TbSortableTests.Render_ShouldShowItsEmptyContentInTheList_WhenItHasNoItems`, `HeldInTests.Sortable_ShouldCenterAnEmptyState_WhenItIsEmpty`, `trailblazor.css`
- [x] A list of the group that refuses the item shows why beside the drop, and a drop there changes neither list. `SortableBoardTests.Handle_ShouldShowWhyAndLeaveBothLists_WhenTheListItGoesToRefuses`
- [x] Escape during a drag cancels it, and the release that follows doesn't open the handle's menu, whether or not the item had moved. `SortableTests.Handle_ShouldLeaveItsMenuClosed_WhenEscapeCancelsAMouseDragBeforeTheRelease`, `SortableTests.Handle_ShouldLeaveItsMenuClosed_WhenEscapeCancelsAFingersHoldBeforeItMoves`
- [x] A click on a handle opens its menu, but a drag's release doesn't. `sortable.js`
- [x] The menu moves the item in one click, and offers no move that goes nowhere. `SortableTests.Menu_ShouldMoveTheItemWithOneClick_WhenAMoveIsChosenFromItsHandle`
- [x] As the menu opens, it asks `CanMove`, one place at a time, about the place each of Move up, Move down, Move to start and Move to end goes and turns off the moves it refuses; it forgets the answers as it closes, and an opening that's closed or replaced stops asking. The helpers' `MoveAsync(item, index)` opens the menu before each step, so it throws at a step the menu turns off, keeping the steps made before it. `TbSortableTests.Menu_ShouldTurnOffTheMovesCanMoveRefuses_WhenItOpens`, `TbSortableTests.Menu_ShouldForgetWhatCanMoveRefused_WhenItCloses`, `TbSortableTests.Menu_ShouldStopAskingForAnOpeningAndKeepNoneOfItsAnswers_WhenTheMenuClosesAndOpensAgainFirst`, `TrailblazorMarkupTests.Sortable_ShouldThrowAtTheStepTheAppRefusesAndKeepTheStepsBefore_WhenMovingAnItem`, `SortableTests.SortableHelpers_ShouldMoveByMenuAndThrowWhereRefused_WhenMovingAnItemToAPlace`
- [x] Only the primary button starts a drag. `pointer-drag.js`
- [x] A drag near the top or bottom of the scrolling area scrolls it. `pointer-drag.js`
- [x] A drag held still near the top or bottom keeps scrolling until the pointer leaves the edge or the drag ends, and a drop lands at the row the scrolling brought under the pointer. `DragScrollTests.Sortable_ShouldKeepScrolling_WhenADragIsHeldStillNearTheBottom`, `DragScrollTests.Sortable_ShouldKeepScrollingUp_WhenADragIsHeldStillNearTheTop`, `DragScrollTests.Sortable_ShouldStopScrolling_WhenThePointerLeavesTheEdge`, `DragScrollTests.Sortable_ShouldStopScrolling_WhenTheDragEnds`, `DragScrollTests.Sortable_ShouldDropWhereTheScrollingBroughtIt_WhenReleasedAfterHoldingStill`, `DragScrollTests.Sortable_ShouldDropWhereTheScrollingBroughtIt_WhenTheBoxScrollsSmoothly`
- [x] Losing the window cancels the drag, since its release would never arrive. `DragScrollTests.Sortable_ShouldCancelTheDrag_WhenTheWindowLosesFocus`
- [x] A box that only starts to overflow during the drag scrolls too. `DragScrollTests.Sortable_ShouldScrollABox_WhenItStartsToOverflowDuringTheDrag`
- [x] A drag held near the start or end of a `Row` that scrolls sideways keeps scrolling it, mirrored in right-to-left text, where the end is on the left, and a drop lands where the scrolling brought it. `DragScrollTests.Sortable_ShouldKeepScrollingSideways_WhenADragIsHeldStillNearTheEndOfARow`, `DragScrollTests.Sortable_ShouldDropPastTheRowsEnd_WhenADragIsHeldNearItsEndUntilTheRowStops`, `DragScrollTests.Sortable_ShouldScrollTowardTheRowsEnd_WhenADragIsHeldNearItsLeftEdgeInRightToLeftText`
- [x] A tall item's handle sits at the top of the item, where it's found to drag, or where `--tb-sortable-handle-align` puts it. `TokensTests.Alignment_ShouldPlaceTheSortableHandleAndTheFieldsText_WhenSetOrLeftAlone`

## Touch

- [x] A finger held on a handle for 300 ms starts a drag, through pointer events, and the page doesn't scroll under it. `pointer-drag.js`
- [x] A tap on a handle opens its menu, which moves the item with no drag. `MoveHandle.cs`
- [x] A slow tap, where the finger rests on a handle past the moment that picks the item up and lifts without moving, still opens the menu and moves nothing, over a slow link too, where the menu isn't on the page yet. A drag that ends back on its handle leaves the menu closed. `SortableTests.Handle_ShouldOpenItsMenu_WhenAFingerRestsOnItForAMomentBeforeLifting`, `MenuOnUseTests.Handle_ShouldOpenItsMenu_WhenAFingerHoldsAndLiftsBeforeTheServerHearsOfIt`, `MenuOnUseTests.Handle_ShouldLeaveItsMenuClosed_WhenADragEndsBeforeTheServerHearsOfIt`
- [x] A swipe on an item's content scrolls the page, since only the handle sets `touch-action: none`. `trailblazor.css`

## Focus

- [x] Focus stays on the handle after a key moves its item. `SortableTests.Keys_ShouldMoveTheItemAndKeepFocusOnItsHandle_WhenPressedOnTheHandle`
- [x] Focus goes back to the handle after a move chosen from its menu with the keyboard. `TbSortable.cs`
- [x] Each handle is named for its item, and says how the keys work. `TbSortableTests.Render_ShouldNameTheListAndEachHandle_WhenGivenItems`
- [x] Screen readers read `EmptyContent` as the list's one item. `TbSortableTests.Render_ShouldShowItsEmptyContentInTheList_WhenItHasNoItems`
- [x] Screen readers hear where the item landed. `TbSortableTests.Keys_ShouldMoveTheItemAndSaySo_WhenPressedOnItsHandle`
- [x] In a list with a `Group`, `Labels.GroupHint` words the handle's key hint. `TbSortableGroupTests.Labels_ShouldWordTheHandlesHint_WhenTheListIsInAGroup`
- [x] After a move to another list, screen readers hear that list's name with the item's place there. `TbSortableGroupTests.ListKey_ShouldMoveTheItemToTheSamePlaceInTheListBesideAndSaySo_WhenPressed`
- [x] `Labels` replaces the handle's name and description, its menu's items and the announcement after a move. `TbSortableTests.Labels_ShouldWordTheHandlesTheirMenuAndTheMove_WhenGiven`
- [x] In forced colors, a refused drop's mark is dashed, and the reason why has a border, since forced colors drop the fill and shadow that were its edge. `SortableTests.RefusedDrop_ShouldShowADashedMarkAndABorderedReason_WhenColorsAreForced`
- [x] In forced colors, a row's drop mark is a border at the item's start or end edge, dashed where it's refused. `SortableRowTests.Handle_ShouldMarkTheItemsStartEdgeWithABorder_WhenColorsAreForcedInARow`

## Telemetry

- [x] With a `TelemetryName`, a move the user asks for that `CanMove` refuses counts `refuse`, not a failure. `TbSortableTests.CanMove_ShouldCountARefusalButNoFailure_WhenItRefusesAMoveInAListWithATelemetryName`
- [x] Asking `CanMove` as a handle's menu opens isn't counted. `TbSortableTests.Menu_ShouldTurnOffTheMovesCanMoveRefuses_WhenItOpens`

## Not applicable

- Pressing Space to lift an item before moving it, as some drag libraries do: the arrows move it at once, so there is no mode to enter or leave.
- Dragging from anywhere on an item: only the handle starts a drag, so an item's text and controls keep their clicks.
- A copy of the item following the pointer: the item dims in place and a line marks the drop.
- Left and Right in a column without a `Group` do nothing, and Up and Down in a `Row` without one open the handle's menu, as a menu button's do: there's no other list to move to.
