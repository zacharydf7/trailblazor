# Drawer

Pattern: [Dialog (modal)](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/), docked to an edge of the window

Familiar apps: the filter panel on a shop's search results, and the share sheet on a phone

## Keyboard

- [x] Opening a drawer moves focus to its first field. `DrawerTests.Drawer_ShouldCloseAndGiveFocusBack_WhenEscapeIsPressed`
- [x] An Enter held on the button that opens a drawer doesn't press anything in it, as in a dialog. `DialogHeldEnterTests.Dialog_ShouldStayOpen_WhenEnterIsHeldOnTheButtonThatOpensIt`
- [x] Escape closes the drawer and gives focus back to the button that opened it. `DrawerTests.Drawer_ShouldCloseAndGiveFocusBack_WhenEscapeIsPressed`
- [x] A `Busy` drawer turns off its close button, and Escape and the backdrop leave it open, as a dialog does; setting `Open` to false still closes it. `TrailblazorMarkupTests.Dialog_ShouldReadBusyAndRefuseToDismiss_WhenTheDrawerIsBusy`, `OverlayExampleTests.DrawerCanDismissExample_ShouldStayBusyUntilTheNoteIsSaved_WhenSaveIsClicked`, `TbDialogTests.Busy_ShouldStillLetTheParentCloseTheDialog_WhenOpenTurnsFalse`
- [x] Tab never reaches the page behind a modal drawer, which is a modal dialog. `DialogTests.Dialog_ShouldFocusTheFirstFieldAndKeepFocusOffThePage_WhenModal`

## Pointer

- [x] The close button closes the drawer and turns `Open` false. `TbDrawerTests.CloseButton_ShouldCloseTheDrawerAndRaiseOpenChanged_WhenPressed`
- [x] `Labels` names the header's buttons. `TbDrawerTests.Labels_ShouldWordTheHeadersButtons_WhenGiven`
- [x] `CanDismiss` can keep the drawer open. `TbDrawerTests.CloseButton_ShouldKeepTheDrawerOpen_WhenCanDismissRefuses`
- [x] A drawer at the start or end fills the window's height against its edge. `DrawerTests.Drawer_ShouldFillTheWindowsHeightAtItsEnd_WhenOpened`
- [x] A drawer at the start opens on the right in right-to-left text. `DrawerTests.Drawer_ShouldOpenOnTheRight_WhenItsAtTheStartOfRightToLeftText`
- [x] A bottom sheet spans the window's width at its bottom edge. `DrawerTests.Drawer_ShouldSpanTheBottomOfTheWindow_WhenItIsABottomSheet`
- [x] The actions stay at the bottom of the drawer, however short the content is, even when a form holds them. `DrawerTests.Drawer_ShouldKeepItsActionsAtTheBottom_WhenItsContentIsShort`, `DialogTests.Dialog_ShouldPinItsActionsToTheBottomOfTheWindow_WhenFullOrMaximized`
- [x] A drawer that isn't modal leaves the page usable beside it. `DrawerTests.Drawer_ShouldLeaveThePageUsable_WhenItIsNotModal`
- [x] A drawer's own `Modal`, `Size` and `Width` take the place of its options' when set; unset, it follows the options, and is modal and `Small` when they don't say. `TbDrawerTests.Open_ShouldPassTheDrawersSettingsToItsDialog_WhenTheyAreSet`, `TbDrawerTests.Options_ShouldReachTheDialogUnderTheDrawersOwnSettings_WhenGiven`, `TbDrawerTests.Open_ShouldOpenAModalDialogAtTheEnd_WhenTrue`

## Touch

- [x] Tapping does what clicking does, and nothing depends on hover. `TbDrawer.razor`
- [x] A finger dragging the header toward the drawer's edge takes the drawer along, and letting go past a third of the way closes it as the close button does: focus goes back to the opener and `Open` turns false. `DrawerSwipeTests.Drawer_ShouldFollowTheFingerAndClose_WhenABottomSheetIsDraggedDownFarEnough`
- [x] A flick toward the edge closes it short of a third of the way, once it has moved at least 48 pixels; a shorter flick slides back. `DrawerSwipeTests.Drawer_ShouldClose_WhenFlickedTowardItsEdge`, `DrawerSwipeTests.Drawer_ShouldSlideBack_WhenFlickedLessThanTheSwipeDistance`
- [x] Letting go slowly before a third of the way slides it back, at once under reduced motion, and so does letting go there after holding still, however fast the drag was; a drag away from the edge doesn't move it. `DrawerSwipeTests.Drawer_ShouldSlideBack_WhenLetGoSlowlyBeforeAThirdOfItsWidthOrDraggedAwayFromItsEdge`, `DrawerSwipeTests.Drawer_ShouldSlideBack_WhenHeldStillShortOfAThirdBeforeLettingGo`
- [x] A drawer at the start swipes toward the right in right-to-left text. `DrawerSwipeTests.Drawer_ShouldCloseTowardTheRight_WhenAStartDrawerIsSwipedInRightToLeftText`
- [x] A mouse drag on the header, or a finger on the body, doesn't move the drawer, so the body's content still scrolls. `DrawerSwipeTests.Drawer_ShouldStayPut_WhenAMouseDragsItsHeaderOrAFingerDragsItsBody`
- [x] A drawer that `CanDismiss` keeps open after a swipe slides back. `DrawerSwipeTests.Drawer_ShouldSlideBack_WhenCanDismissKeepsItOpen`
- [x] A `Busy` drawer, such as one that's saving, doesn't move under a swipe. `DrawerSwipeTests.Drawer_ShouldStayPut_WhenSwipedWhileBusy`
- [x] A drawer without its close button doesn't swipe, and its header leaves touches to the browser. `DrawerSwipeTests.Drawer_ShouldIgnoreSwipes_WhenItHasNoCloseButton`
- [x] `Swipeable="false"` turns swiping off. `TbDrawerTests.Swipeable_ShouldLeaveTheMarkOut_WhenTurnedOff`, `TbDrawerTests.Swipeable_ShouldMarkTheDrawerForItsScript_WhenLeftOn`, `DrawerSwipeTests.Drawer_ShouldIgnoreSwipes_WhenNotMarkedSwipeable`
- [ ] A real swipe on a phone closes a bottom sheet, and a real drag in its body scrolls the content. UNCONFIRMED #332

## Focus

- [x] Screen readers hear a dialog named by the drawer's title. `TbDrawerTests.Open_ShouldOpenAModalDialogAtTheEnd_WhenTrue`
- [x] A modal drawer makes the rest of the page inert, as a modal dialog does. `DialogTests.Dialog_ShouldFocusTheFirstFieldAndKeepFocusOffThePage_WhenModal`
- [x] A drawer slides in from its own edge and back to it as it closes, from the right edge for a start drawer in right-to-left text. `DrawerTests.Drawer_ShouldSlideFromItsOwnEdge_WhenItOpensAndCloses`
- [x] The actions stay in view at the bottom while long content scrolls, with a gap between them and the end of the content. `DrawerTests.Drawer_ShouldKeepItsActionsInView_WhenItsContentScrolls`, `DialogExtrasTests.Actions_ShouldStayClearOfTheEndOfTheContent_WhenItScrolls`
- [x] A field focused behind the sticky actions, such as by Tab, scrolls out from behind them while they fit on one row. `DrawerTests.Drawer_ShouldScrollAFocusedFieldOutFromBehindItsActions_WhenTheyCoverIt`
- [x] In forced colors, the drawer has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, a close that `CanDismiss` refuses counts `refuse`, not a failure or a close. `TbDrawerTests.CloseButton_ShouldCountARefusalButNoFailure_WhenCanDismissRefusesANamedDrawer`

## Not applicable

- Staying open as part of the page's layout, as an app's navigation does: that's `TbAppShell`'s `Aside`, which sits beside the page on a wide window and opens in a drawer on a narrow one, since the library ships the app's layout.
