# Overlay

Pattern: none; a scrim has no pattern of its own, and `Blocking` applies the inert page of a [modal dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/)

Familiar apps: loading scrims over a card or a page, the shade behind a lightbox

## Keyboard

- [x] With `CloseOnClick`, Escape closes the overlay. `OverlayTests.Overlay_ShouldCloseOnAClickOnTheScrimOrEscape_WhenCloseOnClickIsSet`
- [x] Without `CloseOnClick`, Escape does nothing. `TbOverlay.razor`
- [x] Escape closes only the topmost layer of several. `DismissableLayerTests.EscapeKey_ShouldDismissOnlyTopmostLayer_WhenLayersAreNested`
- [x] Escape goes first to a menu, popover or dialog open above the overlay. `OverlayTests.Escape_ShouldCloseTheMenuAndLeaveTheOverlay_WhenAMenuIsOpenAboveIt`, `OverlayTests.Escape_ShouldCloseThePopoverAndLeaveTheOverlay_WhenAPopoverIsOpenAboveIt`, `OverlayTests.Escape_ShouldCloseTheDialogAndLeaveTheOverlay_WhenADialogIsOpenAboveIt`, `OverlayTests.Escape_ShouldCloseTheDialogAndLeaveTheOverlay_WhenAModalDialogIsOpenAboveIt`
- [x] A closable overlay inside a dialog takes Escape before the dialog, which closes on the next press. `OverlayTests.Escape_ShouldCloseTheOverlayBeforeTheDialog_WhenAClosableOverlayIsOpenInsideIt`
- [x] A dialog leaves Escape to a layer inside it only while that layer is topmost. When another layer opened after it, such as a page overlay or one in another window, the dialog takes the key itself. `OverlayTests.Escape_ShouldCloseAPageLayerModal_WhenTheTopmostLayerIsAPageOverlayBelowIt`, `OverlayTests.Escape_ShouldCloseTheFocusedWindow_WhenAnotherWindowHoldsTheTopmostLayer`
- [x] A modeless dialog above the overlay takes Escape only while focus is in it, and otherwise the overlay closes. `OverlayTests.Escape_ShouldCloseTheOverlay_WhenAModelessDialogAboveItHasNoFocus`
- [x] A manual popover that leaves Escape alone, such as a toast without focus, doesn't stop Escape from closing the overlay. `OverlayTests.Escape_ShouldCloseTheOverlay_WhenAManualPopoverIsOpen`
- [x] With `Blocking`, Tab can't reach the page behind. `OverlayTests.Overlay_ShouldKeepFocusFromThePageAndGiveItBack_WhenAPageOverlayIsBlocking`
- [x] A contained `Blocking` overlay makes only its region inert. `OverlayTests.Overlay_ShouldMakeOnlyItsRegionInert_WhenAContainedOverlayIsBlocking`
- [x] Without `Blocking`, the keyboard still reaches what's behind. `TbOverlayTests.Render_ShouldLeaveThePageAlone_WhenNotBlocking`

## Pointer

- [x] With `CloseOnClick`, a click on the scrim closes it, and a click on its content doesn't. `OverlayTests.Overlay_ShouldCloseOnAClickOnTheScrimOrEscape_WhenCloseOnClickIsSet`
- [x] A drag from the content that ends on the scrim doesn't close it, since the click lands on neither. `TbOverlay.razor`
- [x] Without `CloseOnClick`, a click is only reported. `TbOverlayTests.Click_ShouldOnlyReportTheClick_WhenCloseOnClickIsOff`
- [x] A contained overlay catches clicks over its region only. `OverlayTests.Overlay_ShouldCoverOnlyItsRegionAndCatchClicksThere_WhenContained`
- [x] A contained overlay covers what its region layers above the rest, such as a dialog's actions. `DialogExtrasTests.Dialog_ShouldBeCoveredActionsAndAll_WhenAContainedOverlayIsPutOverIt`
- [x] With `LockScroll`, the page behind can't scroll. `OverlayTests.Overlay_ShouldStopThePageScrolling_WhileAPageOverlayLocksScroll`
- [x] `LockScroll` makes up for the width of the scrollbar it takes away, so the page holds still and the overlay reaches the window's edge. `ScrollLockTests.Overlay_ShouldHoldThePageStillAndCoverTheWindow_WhenItTakesAwayAScrollbar`

## Touch

- [x] A tap on the scrim works as a click. `TbOverlay.razor`
- [x] With `LockScroll`, the page doesn't scroll under a finger, in Chromium. `TouchTests.Page_ShouldHoldStill_WhenAFingerSwipesOnWhatLocksIt`
- [ ] With `LockScroll`, the page doesn't scroll under a finger in Safari on a phone. UNCONFIRMED

## Focus

- [x] Focus that was behind a `Blocking` overlay goes back when it closes. `OverlayTests.Overlay_ShouldKeepFocusFromThePageAndGiveItBack_WhenAPageOverlayIsBlocking`
- [x] Focus the user moved elsewhere stays there. `overlay.js`
- [x] What a second `Blocking` overlay covers stays inert when the first closes. `OverlayTests.Overlay_ShouldKeepThePageBlocked_WhenTheFirstOfTwoBlockingOverlaysClosesFirst`
- [x] Of two `Blocking` page overlays opened close together, the later one stays usable. `OverlayTests.Overlay_ShouldLeaveTheLaterOverlayUsable_WhenTwoBlockingOverlaysOpenTogether`, `TbOverlayTests.Render_ShouldGiveTheOverlayALaterOpenOrder_WhenItIsClosedAndShownAgain`
- [x] A contained overlay opened after a `Blocking` page overlay stays inert, since it is drawn below. `OverlayTests.Overlay_ShouldKeepALaterContainedOverlayInert_WhenAPageOverlayIsBlockingAboveIt`
- [x] Dialogs, toasts and announcements stay usable above a `Blocking` overlay. `overlay.js`
- [x] In forced colors, the scrim takes the system's page color but stays see-through, so it still dims the page. `OverlayTests.Scrim_ShouldStaySeeThrough_WhenColorsAreForced`
- [x] When a `Blocking` overlay covers the focused control, focus moves onto the overlay's content, so a screen reader reads its message. Focus goes back when the overlay closes, even when the click that closes it moved focus to an element around the overlay, such as an app shell's main area. `OverlayTests.Overlay_ShouldMoveFocusOntoItsContent_WhenItBlocksAFocusedControl`, `OverlayTests.Overlay_ShouldGiveTheFocusBack_WhenAPressOnItsScrimFocusesAnElementAroundIt`, `OverlayTests.Overlay_ShouldKeepFocusFromThePageAndGiveItBack_WhenAPageOverlayIsBlocking`
- [x] In bUnit, `PressEscapeAsync` waits up to `BunitContext.DefaultWaitTimeout` for the layer's script when the overlay has `data-escape-closes`, as an interactive overlay with `CloseOnClick` does, and throws at once without it. `ScriptWaitTests.Overlay_ShouldWaitForItsScript_WhenCloseOnClickAttachesItLate`, `TbOverlayTests.Driver_ShouldRefuseEscapeAndFindNoClosedOverlay_WhenEscapeDoesntCloseIt`
- [x] When Blazor resumes the page on a new circuit while an overlay is open, the old overlay no longer reacts to Escape or clicks, and what a `Blocking` one held takes input again. `ResumeTests.Layer_ShouldOpenAndCloseAgain_WhenThePageResumesWhileItIsOpen`, `ResumeTests.Page_ShouldTakeInputAgain_WhenItResumesWhileAPartBlocksTheRest`

## Not applicable

- Trapping focus in the overlay, or moving focus there when it wasn't behind it: use a dialog for content that needs an answer.
- Blocking the keyboard by default: an overlay blocks only the pointer unless it has `Blocking`, as for a map locked against clicks.
