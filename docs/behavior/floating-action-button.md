# Floating action button

Pattern: [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/) for the floating button, and [Menu button](https://www.w3.org/WAI/ARIA/apg/patterns/menu-button/) for the speed dial, which is a menu drawn as round actions

Familiar apps: Gmail's compose button, Google Calendar's create button and the new-item button in Android's Files app

## Keyboard

- [x] Enter or Space on a floating button runs its action, as on any button. `TbFabTests.Click_ShouldRunTheAction_WhenClicked`, `TbButtonBase.razor`
- [x] Up on a speed dial's trigger opens it on its last action, and Down, Enter or Space on its first. `FabTests.SpeedDial_ShouldTakeTheMenuButtonsKeys_WhenUsedFromTheKeyboard`
- [x] Up and Down move through the actions, wrapping at the ends, and Home and End jump to the first and last. `FabTests.SpeedDial_ShouldTakeTheMenuButtonsKeys_WhenUsedFromTheKeyboard`
- [x] Escape closes the dial and returns focus to its trigger. `FabTests.SpeedDial_ShouldTakeTheMenuButtonsKeys_WhenUsedFromTheKeyboard`
- [x] Enter chooses the focused action, closes the dial and refocuses the trigger. `FabTests.SpeedDial_ShouldTakeTheMenuButtonsKeys_WhenUsedFromTheKeyboard`
- [x] Tab closes the dial and moves on, as a menu does. `menu.js`

## Pointer

- [x] An extended button's label stays on one line, even where there is little room. `FabTests.Fab_ShouldKeepItsLabelOnOneLineInsideItsFrame_WhenExtended`
- [x] A floating button keeps its corner of the window as the page scrolls, and a click runs its action. `FabTests.Fab_ShouldKeepTheWindowsCornerAndRunItsAction_WhenThePageScrolls`
- [x] In right-to-left text, a button at the end sits on the left. `FabTests.Fab_ShouldSitOnTheLeft_WhenThePageIsRightToLeft`
- [x] A click on a speed dial opens its actions above the trigger, each icon centered over the trigger's, with the first action focused and the plus turned into a cross. `FabTests.SpeedDial_ShouldOpenItsActionsAboveTheTriggerCenteredOverIt_WhenClicked`
- [x] A click on an action runs it and closes the dial. `TbSpeedDialTests.Choose_ShouldRunTheAction_WhenAnActionIsChosen`
- [x] A dial at the top of the window opens below it, and one at a start corner lines up on its start side. `TbSpeedDialTests.Render_ShouldOpenTheActionsAwayFromTheWindowsEdge_WhenGivenAPosition`

## Touch

- [x] A floating button is at least 40 by 40px at its smallest, well over WCAG's 24px minimum target size. `trailblazor.css`
- [x] A fixed button keeps clear of a phone's rounded corners and home bar. `trailblazor.css`
- [ ] The button stays clear of the home bar on a real phone. UNCONFIRMED

## Focus

- [x] A `Disabled` floating button with a `DisabledReason` stays a tab stop, is described by the reason, and shows it in a tooltip next to the button, wherever the button is fixed. `DisabledReasonTests.Render_ShouldDescribeTheFloatingButtonWithItsReason_WhenDisabled`, `ButtonTests.Button_ShouldKeepItsOwnPlaceAndTooltip_WhenOffWithAReason`
- [x] Opening a speed dial focuses its first action, and closing it returns focus to the trigger. `FabTests.SpeedDial_ShouldTakeTheMenuButtonsKeys_WhenUsedFromTheKeyboard`
- [x] A control focused under a button fixed to the window, at the bottom or the top, such as by Tab, scrolls out from under it. `FabTests.Fab_ShouldLeaveAFocusedControlInView_WhenItCoversWhereTheControlIs`, `FabTests.Fab_ShouldLeaveAFocusedControlInView_WhenItIsAtTheTop`

## Screen readers

- [x] A floating button is named by its `Label`, shown as text only when `Extended`. `TbFabTests.Render_ShouldNameTheButtonByItsLabelAndShowOnlyTheIcon_WhenNotExtended`, `TbFabTests.Render_ShouldShowTheLabelAsTheButtonsText_WhenExtended`
- [x] With an `Href` and `NewTab`, it opens a new tab, and "opens in a new tab" follows its name. `NewTabLinkTests.NewTab_ShouldOpenANewTabAndSaySo_WhenSet`
- [x] A speed dial's trigger is a menu button named by its `Label`, and its actions are menu items named by their text. `TbSpeedDialTests.Render_ShouldMakeTheTriggerAFloatingMenuButtonNamedByItsLabel_WhenShown`
- [x] In forced colors, the button keeps a border, though its shadow is dropped. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`
- [x] In forced colors, each speed dial action's icon and label keep their borders, since the list around them has none. `ForcedColorsTests.SpeedDial_ShouldBorderEachAction_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`

## Not applicable

- Hiding the button as the page scrolls down: a control that moves away while someone reaches for it is harder to use, and an app can still hide it.
