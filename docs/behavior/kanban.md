# Kanban board

Pattern: none of its own; each column is a sortable list, whose handles are menu buttons

Familiar apps: Trello, GitHub Projects' board view, Jira's board

## Keyboard

- [x] Up and Down on a card's handle move it within its column, and Left and Right to the column before or after. `KanbanTests.Kanban_ShouldMoveACardAcrossColumns_WhenLeftAndRightArePressedOnItsHandle`
- [x] Enter or Space on a handle opens its menu, which moves within the column or to each other column. `TbKanbanTests.MoveToColumn_ShouldRaiseOnMoveBetweenTheColumns_WhenACardMovesToAnother`
- [x] Enter on a column's collapse button collapses it and opens it again, as on any button, and a card's Left and Right skip a collapsed column. `KanbanTests.Collapse_ShouldKeepFocusOnTheButtonAndOpenAgain_WhenPressed`, `sortable.js`
- [x] With `Lanes`, a card's Left and Right move it to the column before or after in its own lane. `KanbanTests.Lanes_ShouldKeepACardInItsLane_WhenLeftOrRightIsPressed`
- [x] With `Virtualize`, a move key draws the card where it lands, even where no cards were drawn, such as with End or with Right into a column scrolled elsewhere, and scrolls it into view with focus on its handle; the card whose handle has focus stays drawn as the board scrolls away. `KanbanVirtualizeTests.Kanban_ShouldDrawAndFocusTheCard_WhenEndAndHomeMoveItWhereNoCardsAreDrawn`, `KanbanVirtualizeTests.Kanban_ShouldKeepTheFocusedCardAndMoveIt_WhenTheBoardIsScrolledAway`, `TbKanbanVirtualizeTests.OnKey_ShouldDrawTheCardWhereItLands_WhenEndMovesItPastTheCardsDrawn`, `TbKanbanVirtualizeTests.OnListKey_ShouldDrawTheCardInTheNextColumn_WhenItLandsWhereThatColumnIsntDrawn`
- [x] A card moved by its menu keeps focus on its handle, in another column too; with `Virtualize`, a move to the end of a long column draws the card there and scrolls it into view. `KanbanVirtualizeTests.Kanban_ShouldMoveACardToTheEndOfALongColumnAndFocusIt_WhenItsMenuIsUsedByKey`, `KanbanVirtualizeTests.Kanban_ShouldMoveACardToTheEndOfALongColumnAndFocusIt_WhenItsMenuIsClicked`, `TbKanbanVirtualizeTests.MoveToColumn_ShouldDrawTheCardAtTheEndOfTheLongColumn_WhenItsMenuIsUsedFromTheKeyboard`

## Pointer

- [x] Dragging a card's handle onto another column moves it there. `KanbanTests.Kanban_ShouldMoveACardToAnotherColumn_WhenDraggedThere`
- [x] A click on a handle opens the same menu as Enter, the single-pointer way that replaces dragging. `TbKanbanTests.MoveToColumn_ShouldRaiseOnMoveBetweenTheColumns_WhenACardMovesToAnother`
- [x] With `Collapsible`, a column's header button collapses it to its title and count, with no cards or footer, and a collapsed column takes no card. `TbKanbanTests.Collapse_ShouldHideTheCardsAndKeepTheTitleAndCount_WhenTheColumnsButtonIsPressed`, `TbKanbanTests.MoveToColumn_ShouldNotOfferACollapsedColumn_WhenOneIsCollapsed`
- [x] With `Lanes`, a card's menu moves it to any cell, a move gives the cells' `CellId`s, a column's limit counts every lane's cards but doesn't refuse a move between its lanes, and a lane's cells line up across the columns, with a collapsed column narrow. `TbKanbanTests.MoveToColumn_ShouldMoveTheCardToAnotherLanesCell_WhenTheBoardHasLanes`, `TbKanbanTests.Lanes_ShouldRefuseAMoveIntoAFullColumnButNotWithinIt_WhenTheColumnHasALimit`, `KanbanTests.Lanes_ShouldLineUpALanesCellsAcrossTheColumns_WhenShown`, `KanbanTests.Lanes_ShouldNarrowACollapsedColumnAndKeepTheRows_WhenOneCollapses`, `KanbanTests.Lanes_ShouldMoveACardToAnotherLane_WhenMovedThroughItsMenu`, `KanbanTests.Lanes_ShouldKeepTheLaneTitlesInView_WhenTheBoardScrollsSideways`
- [x] With `Virtualize`, dragging a card onto a drawn card of a long column that's scrolled down puts it just there, and the dragged card stays drawn while the board scrolls under the drag. `KanbanVirtualizeTests.Kanban_ShouldDropACardDeepInALongColumn_WhenTheBoardScrollsUnderTheDrag`, `TbKanbanVirtualizeTests.DragToList_ShouldPutTheCardBeforeTheCardDroppedOn_WhenTheLongColumnIsScrolled`
- [x] With `Virtualize`, a card's menu moves it to the end of a long column, whose end isn't drawn, or well past the cards drawn in its own, and draws it there. `TbKanbanVirtualizeTests.MoveToColumn_ShouldDrawTheCardAtTheEndOfTheLongColumn_WhenItsMenuIsClicked`, `TbKanbanVirtualizeTests.Column_ShouldDrawTheCardWhereItLands_WhenItsMenuMovesItWellPastTheCardsDrawn`

## Touch

- [x] A board wider than its container, with no scrollbar of its own to show that it scrolls, fades at each side that has more columns past it, in either direction of text, and a scroll that ends near a column's start comes to rest on that column. `KanbanTests.Kanban_ShouldFadeTheSideWithMoreColumns_WhenItScrollsWithNoScrollbarOfItsOwn`, `trailblazor.css`
- [x] A scrollbar that takes room already shows that the board scrolls, so a board with one has no fade. `scroll-edges.js`
- [ ] Dragging a card by touch, which the sortable list handles, needs a real touch device to confirm; the handle's menu works by tap meanwhile. UNCONFIRMED

## Focus

- [x] A move into a full column is refused, and the reason is read out. `TbKanbanTests.MoveToColumn_ShouldBeRefusedAndReadOut_WhenTheColumnIsFull`
- [x] With `AllowOverLimit`, a move into a full column goes through and reads out that the column is over its limit, but a move between a column's lanes doesn't. Either way, the move that takes a column under its `MinLimit` is read out, but neither a move out of a column already under it nor a move within a column is. `TbKanbanTests.AllowOverLimit_ShouldLetTheCardInAndSayTheColumnIsOver_WhenTheColumnIsFull`, `TbKanbanTests.MinLimit_ShouldSayTheColumnIsUnder_WhenAMoveOutTakesItUnderButNotWhenACardMovesWithinIt`, `TbKanbanTests.MinLimit_ShouldSayNothing_WhenTheColumnWasAlreadyUnder`, `TbKanbanTests.Lanes_ShouldLetAMoveIntoAFullColumnAndSaySo_WhenTheBoardAllowsOverLimit`
- [x] A column under its `MinLimit` says so in words in its header, which join the count in its description, and the move that took it there isn't refused; a collapsed column turns the words like its title; the kits read the limit state. `TbKanbanTests.MinLimit_ShouldSayInTheHeaderAndItsDescription_WhenTheColumnFallsUnderIt`, `TbKanbanTests.Labels_ShouldWordTheLimitsAndWhatMovesReadOut_WhenTheyAreGiven`, `KanbanTests.Kanban_ShouldReadTheLimitStates_WhenACardMovesFromToDoIntoDoing`
- [x] A column's count shows how full it is in words, not only by color, and forced colors keeps the card edges. `KanbanTests.Kanban_ShouldKeepItsCardEdges_WhenColorsAreForced`
- [x] Cards move only between one board's columns, even with two boards on a page. `TbKanbanTests.MoveToColumn_ShouldOfferOnlyItsOwnBoardsColumns_WhenTwoBoardsShowAtOnce`
- [x] Focus stays on a column's collapse button as Enter collapses and opens it, and its `aria-expanded` says which. `KanbanTests.Collapse_ShouldKeepFocusOnTheButtonAndOpenAgain_WhenPressed`
- [x] `@bind-CollapsedColumns` holds the collapsed ids, and a parent's render that passes the same collection keeps the user's choices. `TbKanbanTests.CollapsedColumns_ShouldCollapseTheColumnsGiven_WhenSet`, `TbKanbanTests.CollapsedColumns_ShouldKeepTheUsersToggles_WhenTheParentRendersTheSameOnes`
- [x] A column that opens, even one that started collapsed, takes its place in the cards' move menus. `SortableGroupsTests.Join_ShouldPutAListBackInItsPlace_WhenItLeftAndJoinsAgain`, `TbKanbanTests.Expand_ShouldOfferTheColumnInTheBoardsOrder_WhenItStartedCollapsed`
- [x] With `Lanes`, each lane's cell of a column is a list named by both, such as "Doing, North crew", so screen readers hear the lane. `TbKanbanTests.Lanes_ShouldShowEachLanesCellInEachColumn_WhenGiven`
- [x] With `Virtualize`, a long column draws only the cards near the view and a spacer, hidden from screen readers, for the rest, and each card gives its place among all of its column's cards in `aria-posinset` and `aria-setsize`; a static page draws every card, and a board without it draws every card with no places. `KanbanVirtualizeTests.Kanban_ShouldDrawOnlyTheCardsNearTheView_WhenAColumnHoldsTwoThousand`, `TbKanbanVirtualizeTests.Virtualize_ShouldDrawTheFirstCardsAndASpacerForTheRest_WhenAColumnIsLong`, `TbKanbanVirtualizeTests.OnView_ShouldDrawTheCardsInViewBesideTheHeldOne_WhenTheBrowserReportsThem`, `TbKanbanVirtualizeTests.Virtualize_ShouldDrawEveryCard_WhenThePageIsStatic`, `TbKanbanVirtualizeTests.Render_ShouldDrawEveryCardWithoutPlaces_WhenNotVirtualized`
- [x] With `Virtualize`, each lane's cell draws only its cards near the view, a column that opens again after every column was collapsed still does, and the kits' `MoveAsync` takes a place among all of a long column's cards. `TbKanbanVirtualizeTests.Lanes_ShouldDrawOnlyTheFirstCardsOfALongCell_WhenVirtualized`, `TbKanbanVirtualizeTests.Expand_ShouldKeepTheColumnVirtualized_WhenEveryColumnWasCollapsed`, `TbKanbanVirtualizeTests.Column_ShouldMoveACardToAPlaceAmongAllItsCards_WhenTheColumnDrawsOnlySome`, `KanbanVirtualizeTests.SortableLocator_ShouldMoveACardToAPlaceAmongAllItsCards_WhenTheColumnIsScrolled`
- [ ] That screen readers say a drawn card's place among all of its column's cards, and how their browse modes treat the cards left out, needs a real screen reader to confirm. UNCONFIRMED

## Not applicable

- Adding, editing and deleting cards: the app does that, in `CardTemplate` or `ColumnFooterTemplate`.
- Moving columns: the columns come from the app, in its order.
