# Drop zone

Pattern: none for a drop target; the zone is a named group, the lists' handles reach it through their [menu buttons](https://www.w3.org/WAI/ARIA/apg/patterns/menu-button/), and the item it holds has a menu button of its own

Familiar apps: a trash can on a desktop, a cover photo slot in a photo album, the shift slots of a staff scheduling app

## Keyboard

- [x] Each list of the group offers the zone in its handles' menus by its `Label`, and choosing it moves the item into the zone. `TbDropZoneTests.Menu_ShouldOfferTheZoneByItsLabelAndMoveTheItemIntoIt_WhenChosen`, `DropZoneTests.Menu_ShouldMoveTheItemIntoTheZoneAndFocusItsHandle_WhenChosenWithTheKeys`, `TbDropZoneTests.MoveCardToList_ShouldRaiseTheZonesOnMove_WhenAKanbanCardIsMovedToTheZonesLabel`
- [x] A move from a menu that `Accepts` refuses leaves the item and reads out why. `TbDropZoneTests.Menu_ShouldSayWhyAndKeepTheItem_WhenAcceptsRefusesIt`
- [x] Left and Right on a sortable list's handle, or Up and Down in a `Row`, pass over the zones of the group to the next list, so an arrow key never drops an item in a zone. `DropZoneTests.Keys_ShouldPassOverTheZones_WhenRightIsPressedOnAListsHandle`
- [x] The held item's handle opens a menu that moves it to the end of each list of the group. `TbDropZoneTests.MoveToList_ShouldRaiseTheListsOnMoveWithTheZoneAsWhereItCameFrom_WhenChosenFromTheHeldItem`
- [x] Up and Down on the held item's handle open its menu, since the item has no place to step to within the zone. `sortable.js`
- [x] A disabled zone takes no items, and the lists' menus offer it turned off. `TbDropZoneTests.Drop_ShouldBeRefused_WhenTheZoneIsDisabled`, `MoveHandle.cs`

## Pointer

- [x] An item dragged over the zone from a list of its group marks the whole zone, and a drop anywhere on it raises the zone's `OnMove` with where the item came from. `DropZoneTests.Handle_ShouldRaiseOnMoveAndShowTheItemInTheZone_WhenDraggedOntoIt`, `TbDropZoneTests.Drop_ShouldRaiseOnMoveWithWhereTheItemCameFromAndSaySo_WhenAnItemIsDroppedOnTheZone`
- [x] A zone that refuses the item shows why under it, with a dashed outline, and a drop there changes nothing. `DropZoneTests.Handle_ShouldShowWhyAndLeaveBoth_WhenTheZoneRefusesTheItem`, `TbDropZoneTests.Drop_ShouldShowAndSayWhyAndLeaveBoth_WhenAcceptsRefusesTheItem`
- [x] The held item has a handle that drags it to a list of its group, before the item it's dropped on. `TbDropZoneTests.DragToList_ShouldPutTheHeldItemBeforeTheItemDroppedOn_WhenDraggedOutOfTheZone`, `DropZoneTests.Helpers_ShouldDragAnItemIntoTheZoneAndBackOut_WhenGivenTheZonesLabel`
- [x] A click on the held item's handle opens its menu, but a drag's release doesn't. `sortable.js`

## Touch

- [x] A finger held on the held item's handle starts a drag, as on a sortable list's handle, and a tap opens its menu. `pointer-drag.js`, `MoveHandle.cs`

## Focus

- [x] After a move from a menu, focus goes to the handle of the item the zone now holds. `DropZoneTests.Menu_ShouldMoveTheItemIntoTheZoneAndFocusItsHandle_WhenChosenWithTheKeys`
- [x] After a move into a zone that keeps nothing, focus goes to the zone. `DropZoneTests.Menu_ShouldFocusTheZone_WhenAnItemMovesIntoAZoneThatKeepsNothing`
- [x] The zone is a group named by its `Label`, and shows its `EmptyContent` while it holds nothing. `TbDropZoneTests.Render_ShouldNameTheZoneAndShowItsEmptyContent_WhenItHoldsNoItem`
- [x] The held item's handle is named for the item and says how to open its menu. `TbDropZoneTests.Render_ShouldShowTheItemWithAHandleNamedForIt_WhenItHoldsOne`
- [x] Screen readers hear the zone's label after a move into it, and the list's place after a move out. `TbDropZoneTests.Drop_ShouldRaiseOnMoveWithWhereTheItemCameFromAndSaySo_WhenAnItemIsDroppedOnTheZone`, `TbDropZoneTests.MoveToList_ShouldRaiseTheListsOnMoveWithTheZoneAsWhereItCameFrom_WhenChosenFromTheHeldItem`
- [x] `Labels` rewords the handle, its menu and the announcement after a move into the zone. `TbDropZoneTests.Labels_ShouldWordTheAnnouncementAndTheHandle_WhenGiven`
- [x] In forced colors, the outline of a zone under a drag stays, dashed where it refuses, and the reason why has a border. `DropZoneTests.RefusedDrop_ShouldShowADashedOutlineAndABorderedReason_WhenColorsAreForced`
- [x] Muted and toned text in a zone under a drag has 4.5:1 contrast in every palette and theme (WCAG 1.4.3). `StateContrastTests.Text_ShouldMeetContrastMinimum_WhenItsRowCardOrOptionIsChosen`

## Telemetry

- [x] With a `TelemetryName`, a move into or out of the zone counts `move` with its input, and a refusal counts `refuse`; hovering counts nothing. `TbDropZoneTests.Telemetry_ShouldCountMovesInAndOutAndARefusal_WhenTheZoneHasATelemetryName`

## Not applicable

- Holding several items: a zone holds one, and a place that holds several in order is a sortable list of the group.
- Dropping files from the computer: that is the file upload's drop zone.
- Moving the held item within the zone: it has no other place there, so Up and Down on its handle open its menu.
