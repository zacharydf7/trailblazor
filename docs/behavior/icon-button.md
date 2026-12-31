# Icon button

Pattern: [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/)

Familiar apps: the icon bars in Gmail and Google Docs, GitHub's issue actions

## Keyboard

- [x] Enter and Space activate it, as on a [button](button.md). `ButtonTests.IconButton_ShouldTurnItsToggleOffAndOn_WhenSpaceThenEnterIsPressed`
- [x] Enter and Space turn it on or off when `Pressed` is bound. `ButtonTests.IconButton_ShouldTurnItsToggleOffAndOn_WhenSpaceThenEnterIsPressed`
- [x] A `Mixed` toggle is exposed as mixed and drawn apart from on and off, and a press turns it on. `TbButtonTests.Click_ShouldTurnAMixedToggleOn_WhenPressed`, `ButtonTests.IconButton_ShouldDrawAMixedToggleApartFromOnAndOff_WhenMixed`
- [x] Escape hides a shown tooltip without moving focus. `TooltipTests.Tooltip_ShouldDescribeTheTriggerAndCloseOnEscape_WhenTheTriggerHasFocus`

## Pointer

- [x] A click runs `OnClick`. As with a button, a disabled or loading one ignores it, and so does one whose last click is still running. `TbButtonBase.cs`, `TbButtonBusyTests.Click_ShouldCallOnClickOnce_WhenClickedTwiceWhileTheHandlerRuns`
- [x] A loading one shows a spinner in place of its icon and keeps its name. `TbIconButtonTests.Render_ShouldShowTheSpinnerInsteadOfTheIcon_WhenLoading`
- [x] With `ShowTooltip`, resting on it shows its name after a short delay. `TooltipTests.Tooltip_ShouldWaitBeforeAppearing_WhenThePointerArrives`
- [x] Without `ShowTooltip`, no tooltip shows. `TbIconButtonTests.Render_ShouldShowNoTooltip_WhenShowTooltipIsNotSet`
- [x] A click doesn't leave the tooltip open. `TooltipTests.Tooltip_ShouldStayClosed_WhenTheTriggerIsClicked`
- [x] The tooltip closes when the pointer leaves. `TooltipTests.Tooltip_ShouldClose_WhenThePointerLeaves`
- [x] With `PressedLook.Quiet`, a pressed toggle shows a tint and a bar in its text color, and the bar stands out by at least 3:1 from the tint, the page and a hovered or selected tree row. `TokensTests.PressedToggle_ShouldStandOutAndKeepItsTextReadable_WhenAPaletteAndThemeAreApplied`, `TbButtonTests.Render_ShouldMarkTheQuietLook_WhenGivenAPressedLook`, `ButtonTests.IconButton_ShouldDrawTheQuietBar_WhenPressedOnASelectedTreeRow`

## Touch

- [x] A tap activates it and doesn't leave a tooltip open, since the press hides it and cancels its timer. `tooltip.js`
- [x] With `ShowTooltip`, a finger held on it for half a second shows its name, and that press doesn't activate it. `TooltipTests.Tooltip_ShouldShowAndHoldBackTheClick_WhenATouchIsHeldOnItsTrigger`
- [x] The smallest size keeps a square target of at least 26px. `trailblazor.css`
- [x] The hover color doesn't stay on after a tap. `TouchTests.Button_ShouldLookAsBefore_WhenTappedOnAPhone`

## Focus

- [x] Keyboard focus shows a ring. `trailblazor.css`
- [x] Keyboard focus shows the tooltip, and its name isn't read twice. `ButtonTests.IconButton_ShouldShowItsNameWithoutDescribingItself_WhenFocusedWithShowTooltip`
- [x] With an `Href` and `NewTab`, it opens a new tab, and "opens in a new tab" follows its name for screen readers and in its `ShowTooltip` tooltip. `NewTabLinkTests.NewTab_ShouldOpenANewTabAndSaySo_WhenSet`, `NewTabLinkTests.NewTab_ShouldShowTheHintInTheTooltip_WhenAnIconButtonShowsItsName`
- [x] Focus left by a click doesn't bring the tooltip back. `TooltipTests.Tooltip_ShouldStayClosed_WhenFocusReturnsToTheTriggerAfterAClickElsewhere`
- [x] A focusable disabled one stays in the tab order, and a loading one keeps focus. `TbButtonBase.razor`
- [x] A disabled one with a `DisabledReason` stays in the tab order, is described by the reason, and with `ShowTooltip` shows its name and the reason in one tooltip. `DisabledReasonTests.Render_ShouldShowTheNameAndTheReasonInOneTooltip_WhenAnIconButtonIsDisabledWithAReason`
- [x] In forced colors, each variant keeps a border. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`

## Not applicable

- A tooltip by default: it's opt-in with `ShowTooltip`, since a familiar icon in a labeled row doesn't need one.
