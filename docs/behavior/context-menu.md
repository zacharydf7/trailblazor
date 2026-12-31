# Context menu

Pattern: [Menu](https://www.w3.org/WAI/ARIA/apg/patterns/menubar/); WAI-ARIA has no context menu pattern of its own

Familiar apps: Windows and macOS context menus, VS Code's editor and explorer, Google Docs and Figma

## Keyboard

- [x] Shift+F10 or the context menu key on an element in the area opens the menu below it, on its first item. `ContextMenuTests.Key_ShouldOpenTheMenuBelowTheFocusedElementAndEscapeReturnFocus_WhenPressed`
- [x] The contextmenu event some browsers fire for those keys, as the key is pressed or let go, doesn't move the menu. `ContextMenuTests.Key_ShouldOpenTheMenuBelowTheFocusedElementAndEscapeReturnFocus_WhenPressed`
- [x] With `Disabled`, those keys are left to the browser, which opens its own menu. `ContextMenuTests.Key_ShouldBeLeftToTheBrowser_WhenTheContextMenuIsDisabled`
- [x] Enter chooses the item, closes the menu and returns focus to where it was when the menu opened. `ContextMenuTests.Item_ShouldRunCloseAndReturnFocus_WhenChosenWithEnter`
- [x] Holding Enter on an item chooses it once, and does nothing to the element focus goes back to, such as a button or a tree's row. `MenuHeldEnterTests.ContextMenu_ShouldRunTheItemOnceAndPressNothingElse_WhenEnterIsHeldOnIt`, `MenuHeldEnterTests.ContextMenu_ShouldLeaveTheTreeRowAsItWas_WhenEnterIsHeldOnAnItem`
- [x] Escape closes a submenu first, then the menu, returning focus each time. `ContextMenuTests.Escape_ShouldCloseASubmenuFirstThenTheMenu_WhenPressedTwice`
- [x] The arrows, Home, End, letters, Space, Tab, submenus and right-to-left keys work as in a menu. `menu.js`

## Pointer

- [x] A right-click opens the menu with its corner at the pointer and its first item focused. `ContextMenuTests.RightClick_ShouldOpenTheMenuAtThePointerWithTheFirstItemFocused_WhenOnTheTarget`
- [x] Near the window's bottom-right corner, the menu opens above and to the left of the pointer. `ContextMenuTests.RightClick_ShouldKeepTheMenuInsideTheWindow_WhenNearItsBottomRightCorner`
- [x] In right-to-left text, the menu opens toward the left of the pointer. `ContextMenuTests.RightClick_ShouldOpenTheMenuTowardTheLeft_WhenThePageIsRightToLeft`
- [x] On an element with a `data-context-key`, the menu shows only once the items for that key are drawn. `ContextMenuTests.RightClick_ShouldShowOnlyTheKeysItems_WhenOnAnElementWithAKey`, `TbContextMenuTests.Opening_ShouldDrawTheItemsAndMarkTheMenuForTheKey_WhenTheScriptAsksForAKey`
- [x] A right-click on another key while the menu is open moves it there with that key's items, and it stays open when the button is let go. `ContextMenuTests.RightClick_ShouldMoveTheMenu_WhenAnotherKeyIsRightClickedWhileItIsOpen`
- [x] A click outside closes the menu and leaves focus where the click put it. `ContextMenuTests.Click_ShouldCloseTheMenuAndLeaveFocusWhereItWent_WhenOutsideIt`
- [x] A right-click on the menu itself opens no other menu. `menu.js`
- [x] With `Disabled`, a right-click opens the browser's own menu. `ContextMenuTests.RightClick_ShouldLeaveTheBrowsersMenu_WhenTheContextMenuIsDisabled`
- [x] With `KeyedOnly`, a right-click, a long press or Shift+F10 outside the elements with a `data-context-key` opens the menu of a context menu around this one, or else the browser's own menu, and the testing helpers open it only on a key. An empty key keeps the menu closed there too, and a menu around it gets the key of its own keyed element. `SchedulerMoveTests.Menu_ShouldOpenOnAnEventOnly_WhenRightClickedOrOnShiftF10`, `SchedulerMenuTests.Menu_ShouldBeTheEventsOrTheOneAroundTheScheduler_WhenOpenedOnAnEventOrAnEmptySlot`, `SchedulerMenuTests.LongPress_ShouldOpenTheMenuOfWhatItRestsOn_WhenAFingerRestsOnAnEventOrASlot`, `ContextMenuTests.RightClick_ShouldGiveTheOuterMenuItsOwnKey_WhenTheInnerMenusKeyIsEmpty`, `TbContextMenuTests.Render_ShouldMarkTheTargetKeyedOnly_WhenKeyedOnlyIsSet`, `TbContextMenuTests.Driver_ShouldOpenOnlyOnAKey_WhenTheMenuIsKeyedOnly`
- [x] A right-click on another key before the server has drawn the first one's items shows only the last key's items, even when the last is the key already drawn. `ContextMenuTests.RightClick_ShouldShowTheLastKeysItems_WhenARightClickFollowsBeforeTheServerAnswers`
- [x] Scrolling the page closes the menu, which would otherwise stay over something else. `ContextMenuTests.Scroll_ShouldCloseTheMenu_WhenThePageScrolls`
- [x] A click elsewhere, or a scroll, before the server has drawn a key's items keeps the menu from opening late. `ContextMenuTests.Click_ShouldKeepTheMenuClosed_WhenItLandsOutsideBeforeTheServerAnswers`, `ContextMenuTests.Scroll_ShouldKeepTheMenuClosed_WhenThePageScrollsBeforeTheServerAnswers`
- [x] In a context menu nested in another's area, a right-click opens only the inner menu, and the outer one's items stay as they were. `ContextMenuTests.RightClick_ShouldOpenOnlyTheInnerMenu_WhenOnANestedContextMenusArea`, `TbContextMenuTests.Opening_ShouldLeaveAnOuterMenusItemsAlone_WhenAnInnerMenuAsksForAKey`
- [x] Hovering, submenus and the item under the pointer work as in a menu. `menu.js`

## Touch

- [x] A touch that rests on the area for half a second opens the menu, which stays open as the finger lifts; a tap opens nothing. A button or link under the finger isn't clicked as it lifts, nor is an item of a menu that opened under it. `ContextMenuTests.LongPress_ShouldChooseNothing_WhenTheMenuOpensUnderTheFingerAndItLifts`, `ContextMenuTests.LongPress_ShouldOpenTheMenuAndKeepItOpen_WhenATouchRestsOnTheTargetAndLifts`, `ContextMenuTests.LongPress_ShouldNotClickTheButtonItRestedOnButLeaveTheNextTapAlone_WhenTheFingerLifts`
- [x] If the resting finger picks up something to drag before then, the half second starts over from the pickup, so the finger has time to start moving. `DockManagerTabMenuTests.Dock_ShouldOpenATabsMenuAndPutTheTabDown_WhenAFingerRestsOnItLongerThanItTakesToPickItUp`
- [x] A context menu the browser itself asks for in that time, as some do for a resting finger, is ignored, and the browser's own menu stays closed. `DockManagerTabMenuTests.Dock_ShouldKeepHoldOfATab_WhenTheBrowserAsksForAMenuWhileTheFingerStillHasTimeToMove`
- [x] A touch that moves more than a few pixels opens nothing, even on an area that doesn't pan, such as a map. `ContextMenuTests.LongPress_ShouldOpenNothing_WhenTheTouchMovesBeforeTheDelay`
- [x] A mouse opens the menu only with its right button, not by holding the left one. `ContextMenuTests.MouseHold_ShouldOpenNothing_WhenTheLeftButtonRestsOnTheTarget`
- [x] iOS shows no callout of its own for a link or image pressed in the area. `trailblazor.css`
- [x] `ItemSize` sizes the items of the menu and its submenus, through a size class on the menu's list. `TbContextMenuTests.ItemSize_ShouldSizeTheMenusList_WhenGiven`, `trailblazor.css`

## Focus

- [x] Opening by pointer or key focuses the first item, and closing returns focus to what had it before. `ContextMenuTests.Key_ShouldOpenTheMenuBelowTheFocusedElementAndEscapeReturnFocus_WhenPressed`
- [x] A control outside the menu that takes focus after the menu starts to close keeps it, as with a menu. `menu.js`
- [x] A menu that closes and opens again before the browser has reported either, as Escape and the menu key pressed in quick succession can do, takes focus on its first item again. `ContextMenuTests.Menu_ShouldFocusItsFirstItemAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither`
- [x] In forced colors, the open menu has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the item whose submenu is open takes the system's highlight colors, as in a menu. `MenuTests.SubMenu_ShouldHighlightTheItemThatOpenedIt_WhenColorsAreForced`
- [x] When the chosen item's handler removes what the menu was opened on, focus moves to the control that took its place, or the one before it, instead of falling to the page. `FocusFallbackTests.ContextMenu_ShouldFocusTheNextControl_WhenItsItemRemovesWhatItWasOpenedOn`
- [x] The menu fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`

## Testing helpers

- [x] The menu counts each open and close in `data-open-commits` on its list once the app's `OpenChanged` has finished, and Playwright's `ChooseAsync` waits for it as the menu opens and as the choice closes it, unless the item has `KeepOpen`. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`
- [x] `ItemsAsync` and `IsDisabledAsync` open the menu to read its items and close it again. `HelperReadTests.ContextMenu_ShouldListItsItemsAndSayWhichAreDisabled_WhenOpenedOnAKey`, `HelperReadTests.Menus_ShouldListTheirItemsAndASubmenus_WhenTheHelpersAreUsed`
- [x] A context menu that its own item removes reports its close to `OpenChanged`, as a menu does. `PopupRemovedTests.ContextMenu_ShouldReportItsClose_WhenItsItemRemovesIt`
- [x] In bUnit, `ChooseAsync` raises `OpenChanged` as the menu opens and as the choice closes it; a `KeepOpen` item leaves it open until the next right-click. `TrailblazorMarkupTests.ContextMenu_ShouldTellTheAppItOpenedAndClosed_WhenItemsAreChosen`

## Not applicable

- A trigger button, `aria-haspopup` and `aria-expanded`: nothing on screen opens a context menu.
- Opening from code: a context menu opens where the user points.
