# Tooltip

Pattern: [Tooltip](https://www.w3.org/WAI/ARIA/apg/patterns/tooltip/)

Familiar apps: Windows and macOS toolbar tips, VS Code's toolbar, a browser's `title` tips

## Keyboard

- [x] Tabbing to the trigger shows the tooltip at once. `TooltipTests.Tooltip_ShouldShow_WhenTheKeyboardBringsFocusBackAfterAClick`
- [x] With `Focusable`, a trigger with no control in it, such as text or an icon, is a tab stop while it has a tooltip. It gets a focus ring and the tooltip's text as its description, which isn't also read as its content. A `tabindex` of the app's own wins. `TooltipTests.Focusable_ShouldLetTheKeyboardShowTheTooltip_WhenItsTriggerIsAnIcon`, `TbTooltipTests.Focusable_ShouldMakeTheTriggerATabStop_WhenItHasATooltip`, `TbTooltipTests.Focusable_ShouldLeaveTheAppsOwnTabIndex_WhenGivenOne`
- [x] At build time, analyzer rule TB024, a suggestion, points out a tooltip whose markup has nothing that takes focus. `ComponentAnalyzerTests.ComponentAnalyzer_ShouldSuggestATabStop_WhenNothingInATooltipTakesFocus`, `ComponentAnalyzerTests.ComponentAnalyzer_ShouldReportNothing_WhenTheKeyboardMayReachATooltip`
- [x] Tabbing away hides it. `TooltipTests.Tooltip_ShouldClose_WhenFocusMovesAway`
- [x] Escape hides it while the trigger has focus. `TooltipTests.Tooltip_ShouldDescribeTheTriggerAndCloseOnEscape_WhenTheTriggerHasFocus`
- [x] Escape also hides a tooltip the pointer opened, wherever focus is. `tooltip.js`
- [x] Escape hides a tooltip held open with `Open` and sets `Open` back to null, and so does another tooltip showing. A tooltip held open or shut ignores hover, focus and a long press (focus and long press: `tooltip.js`). Released to null, it hides unless the pointer or focus is on it. `TooltipTests.Open_ShouldHoldTheTooltipUntilEscapeHandsItBack_WhenTheAppSetsIt`, `TbTooltipTests.Open_ShouldMarkTheBubbleAndReportADismissal_WhenTheAppHoldsItOpen`, `TooltipTests.Open_ShouldHideTheHeldTooltip_WhenReleasedOrAnotherShows`, `TooltipTests.Open_ShouldLeaveTheTooltipShowing_WhenReleasedWhileItsTriggerHasKeyboardFocus`
- [x] Escape also stops a tooltip still waiting out its show delay. `TooltipTests.Tooltip_ShouldStayHidden_WhenEscapeIsPressedDuringItsShowDelay`
- [x] The Escape that hides a tooltip doesn't also close the dialog around it. `DialogTests.Dialog_ShouldHideTheTooltipFirstAndCancelNext_WhenEscapeIsPressedWithATooltipOpen`
- [x] A disabled button that stays focusable shows its tooltip on Tab. `ButtonTests.Button_ShouldStayInTheTabOrderAndShowItsTooltip_WhenDisabledButFocusable`

## Pointer

- [x] Resting the pointer on the trigger shows the tooltip after a delay. `TooltipTests.Tooltip_ShouldWaitBeforeAppearing_WhenThePointerArrives`
- [x] A pointer that leaves before the delay ends shows nothing. `tooltip.js`
- [x] Leaving the trigger hides the tooltip after a delay. `TooltipTests.Tooltip_ShouldClose_WhenThePointerLeaves`
- [x] Moving onto the bubble keeps it open, across the gap too. `TooltipTests.Tooltip_ShouldStayOpen_WhenThePointerMovesOntoIt`
- [x] Pressing a trigger that's a control hides the tooltip. `TooltipTests.Tooltip_ShouldClose_WhenTheTriggerIsPressedWhileItShows`
- [x] A click on a control leaves its tooltip closed while the pointer stays on the trigger. `TooltipTests.Tooltip_ShouldStayClosed_WhenTheTriggerIsClicked`
- [x] It follows the trigger as the page scrolls. `AnchoredPositionTests.Scroll_ShouldKeepFloatingAttached_WhenScrollContainerScrolls`
- [x] It flips to the other side when there's no room. `AnchoredPositionTests.CreateAsync_ShouldFlipToTop_WhenThereIsNoRoomBelow`
- [x] Once the pointer shows a tooltip, the next one it reaches shows at once, as along a toolbar, until half a second after the last one hides. A tooltip shown for keyboard focus doesn't count, so a pointer passing by leaves it alone. `TooltipTests.Tooltip_ShouldShowAtOnce_WhenThePointerMovesOnFromAnotherThatShowed`, `TooltipTests.Tooltip_ShouldShowAtOnce_WhenThePointerReachesItSoonAfterAnotherHid`, `TooltipTests.Tooltip_ShouldKeepAFocusedTriggersTooltip_WhenThePointerPassesAnotherTrigger`
- [x] Only one tooltip shows at a time, so hovering a trigger hides the one showing for keyboard focus or still waiting out its hide delay. `TooltipTests.Tooltip_ShouldHideTheFocusedTriggersTooltip_WhenAnotherTriggerIsHovered`, `TooltipTests.Tooltip_ShouldHideOneWaitingToHide_WhenAnotherShows`
- [x] Hovering a natively disabled trigger shows its tooltip. `TooltipTests.Tooltip_ShouldShow_WhenItsDisabledTriggerIsHovered`
- [x] A tooltip placed to the side in a narrow window stays on screen, overlapping its trigger if it must. `NarrowPlacementTests.Tooltip_ShouldStayInsideTheWindow_WhenNeitherSideHasRoom`
- [x] Long text wraps to fit beside the trigger when it can, and holds still there. `NarrowPlacementTests.Tooltip_ShouldWrapBesideItsTriggerAndHoldStill_WhenItsTextCanWrap`
- [x] A tooltip forced over its trigger lets a press through to the trigger, so it's the one case where moving onto the bubble doesn't keep it open. `NarrowPlacementTests.Trigger_ShouldTakeTheClick_WhenItsTooltipCoversIt`
- [x] A tooltip goes back to its natural width once the window has room for it. `NarrowPlacementTests.Tooltip_ShouldGoBackToItsNaturalWidth_WhenTheWindowWidens`
- [x] No tooltip opens while a mouse button is held, as during a drag. `GridCutTextTests.Tooltip_ShouldStayAway_WhenAPressSelectsCells`
- [x] Placed at the start, a long tooltip wraps to fit there too. `NarrowPlacementTests.Tooltip_ShouldWrapBeforeItsTrigger_WhenPlacedAtTheStart`

## Touch

- [x] A touch neither starts a tooltip's show delay nor hides a tooltip when it leaves the trigger, so a tap on an enabled button shows no tooltip, and a text field's tooltip stays when the finger lifts. `TooltipTests.Tooltip_ShouldNotStartItsWait_WhenATouchArrives`, `TooltipTests.Tooltip_ShouldStay_WhenATouchLeavesItsTrigger`
- [x] A finger held still on a trigger for half a second shows its tooltip, and that press doesn't click the trigger or open the browser's menu, even when the browser fires its menu sooner than the half second. `TooltipTests.Tooltip_ShouldShowAndHoldBackTheClick_WhenATouchIsHeldOnItsTrigger`, `TooltipTests.Tooltip_ShouldShowAtOnce_WhenTheBrowserSendsContextMenuDuringAHeldTouch`, `TooltipTests.Tooltip_ShouldShowAndHoldBackTheClick_WhenARealTouchIsHeldOnItsTrigger`
- [x] A press that lifts or moves sooner is a tap or a scroll, and a click more than a second after a long press lifted is the trigger's own. `TooltipTests.Tooltip_ShouldStayHiddenAndLetTheClickThrough_WhenATouchTaps`, `TooltipTests.Tooltip_ShouldStayHidden_WhenATouchMovesBeforeTheLongPress`, `TooltipTests.Trigger_ShouldTakeAClick_WhenItComesLongAfterALongPressLifted`
- [x] A text field keeps the platform's long press, and inside a context menu area or a sortable item their own long press wins. `TooltipTests.Tooltip_ShouldLeaveTheLongPressAlone_WhenItsTriggerIsATextFieldOrInAContextMenu`
- [x] A tap into a text field shows it, since a text field's focus counts as keyboard focus. `tooltip.js`
- [x] A tap on a trigger that isn't a control and sits in none, such as a relative timestamp or cut-off text, shows its tooltip too; inside a button, or a grid's cell or row that takes the tap, the tap is theirs. `TimestampTests.Relative_ShouldShowTheExactTime_WhenTapped`, `TextTests.FullText_ShouldShowItsTooltip_WhenTapped`, `TimestampTests.Relative_ShouldLeaveTheTapToTheButton_WhenInsideOne`
- [x] A tap on a button marked `aria-disabled` shows its tooltip, since the tap does nothing else, and a tap elsewhere hides it. `ButtonTests.Button_ShouldSayWhyItIsOff_WhenHoveredFocusedOrTapped`

## Focus

- [x] Focus handed back after a mouse click, such as by a dialog closed with the mouse, shows no tooltip. `TooltipTests.Tooltip_ShouldStayClosed_WhenFocusReturnsToTheTriggerAfterAClickElsewhere`
- [x] Focus handed back by a menu or popover that Escape closes shows the trigger's tooltip. `TooltipPopupTests.Tooltip_ShouldShowWithoutAnError_WhenEscapeClosesTheMenuOnItsTrigger`, `TooltipPopupTests.Tooltip_ShouldShowWithoutAnError_WhenEscapeClosesThePopoverOnItsTrigger`
- [x] A text field shows its tooltip on any focus. `DialogTests.Dialog_ShouldHideTheTooltipFirstAndCancelNext_WhenEscapeIsPressedWithATooltipOpen`
- [x] The tooltip's text is the trigger's description. `TooltipTests.Tooltip_ShouldDescribeTheTriggerWithItsContent_WhenGivenRichContent`
- [x] The description comes back when the trigger re-renders. `TooltipTests.Tooltip_ShouldStillDescribeTheTrigger_WhenTheTriggerRewritesItsDescription`
- [x] A tooltip turned off neither shows nor describes. `TooltipTests.Tooltip_ShouldNeitherShowNorDescribe_WhileItIsTurnedOff`
- [x] With `Describes` turned off, the tooltip takes its description back from the trigger, and gives it back when turned on again. `TooltipTests.Tooltip_ShouldTakeBackAndGiveBackItsDescription_WhenDescribesTurnsOffAndOn`
- [x] A tooltip on a static page shows and describes its trigger. `TooltipTests.Tooltip_ShouldShowAndDescribeItsTrigger_WhenThePageIsStatic`
- [x] In forced colors, the tooltip has a border, since its dark fill is dropped there, and no arrow, which would cut a gap in that border. `TooltipTests.Tooltip_ShouldHaveABorder_WhenColorsAreForced`, `TooltipTests.Arrow_ShouldBeHidden_WhenColorsAreForced`
- [x] A word longer than its line breaks to fit. `LongWordsTests.Messages_ShouldBreakAWordToFit_WhenItIsLongerThanALine`
- [x] A tooltip fades in, and in Chrome and Edge fades out once hidden; one replaced by another closes and leaves screen readers and role queries at once, though it may still be fading out, and still describes its trigger. With reduced motion it shows and hides at once. `TooltipTests.Tooltip_ShouldHideOneWaitingToHide_WhenAnotherShows`, `ToggleItemsTests.Item_ShouldShowItsName_WhenTheKeysMoveFocusToAnIconOnlyItem`, `TooltipTests.Tooltip_ShouldStillDescribeTheTrigger_WhenItHasShownAndClosed`, `trailblazor.css`

## Not applicable

- Enter or Space closing the tooltip: it still describes a focused control, and familiar libraries differ.
- Staying open while the pointer or focus is still on its trigger: it hides when either one leaves, which WCAG 1.4.13 allows.
- Links or buttons in the bubble: the keyboard can't reach it, so that content belongs in a popover.
