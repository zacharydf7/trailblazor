# Chip

Pattern: [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/), including its toggle form

Familiar apps: a mail app's recipient chips, the filter chips on a shopping or search page

## Keyboard

- [x] Enter or Space runs a chip that is a button, and turns a filter chip on or off. `TbChip.razor`
- [x] Tab reaches a chip's action and then its remove button. `TbChip.razor`
- [x] Enter on the remove button removes the chip. `ChipTests.Chip_ShouldPassFocusToTheChipInItsPlace_WhenRemovedWithTheKeyboard`
- [x] Delete or Backspace on either part removes the chip. `TbChipTests.KeyDown_ShouldAskToBeRemoved_WhenGivenARemovalKey`
- [x] Backspace on a chip that can be removed doesn't go back a page in the browsers that still would. `ChipTests.Chip_ShouldKeepBackspaceFromGoingBack_WhenItCanBeRemoved`
- [x] A disabled chip's keys do nothing. `TbChipTests.KeyDown_ShouldDoNothing_WhenTheChipIsDisabled`

## Pointer

- [x] A click turns a filter chip on or off, and a check shows while it's on. `TbChipTests.Click_ShouldToggleAndShowACheck_WhenBoundToSelected`
- [x] A click runs a chip with `OnClick`, and it isn't a toggle. `TbChipTests.Click_ShouldRunOnClickFromAPlainButton_WhenOnClickIsSet`
- [x] A click on the remove button asks to remove the chip and doesn't run the chip's action. `TbChipTests.Click_ShouldAskToBeRemovedWithANamedButton_WhenOnRemoveIsSet`
- [x] While an async `OnRemove` runs, another click on the remove button doesn't ask again, and a held Delete or Backspace asks only once. `TbChipTests.Click_ShouldAskOnce_WhenTheRemoveButtonIsClickedAgainWhileOnRemoveRuns`, `TbChipTests.KeyDown_ShouldAskOnce_WhenARemovalKeyIsHeld`
- [x] A link chip is a real link until it is disabled. `TbChipTests.Render_ShouldLinkToTheAddressUnlessDisabled_WhenHrefIsSet`
- [x] On a link chip, `NewTab` opens a new tab and tells screen readers so, and `ForceLoad` loads a whole new page. `NewTabLinkTests.NewTab_ShouldOpenANewTabAndSaySo_WhenSet`, `NewTabLinkTests.ForceLoad_ShouldMarkTheLink_WhenSet`
- [x] A chip with no action is plain text with nothing to click. `TbChipTests.Render_ShouldBePlainTextInASoftNeutralPill_WhenItHasNoActions`
- [x] With `TimeInteractions` on and a `TelemetryName`, the browser times a click on the chip or its remove button to the paint after the app has handled it, which is when the chip's `data-commits` changes or the chip leaves the page, and it's recorded in `trailblazor.interaction.duration` under `TbChip`. A click on the remove button, or Delete or Backspace, while an earlier `OnRemove` runs counts in `data-commits` at once, so the first click's time runs until both are answered. A disabled or static chip, one that only links and one without a name carry no mark. `InteractionTimingTests.Chip_ShouldTimeTheClickUntilTheAppAnswers_WhenItsHandlerTakesAWhile`, `InteractionTimingTests.Chip_ShouldRecordNoTime_WhenItHasNoTelemetryName`, `InteractionDurationTests.Chip_ShouldCarryTheMarkOnTheButtonsThatRunItsHandlers_WhenTimingIsOn`, `InteractionDurationTests.Chip_ShouldCountTheRemovalItIgnores_WhenAnEarlierOneStillRuns`, `InteractionDurationTests.Mark_ShouldBeLeftOff_WhenTabsChipsAndListBoxesRenderStatically`, `InteractionDurationTests.Root_ShouldRecordTheTabsChipsAndListBoxesTimes_WhenTheyWereShown`
- [x] A chip's hover fill fades in over the fast motion token, and changes at once with reduced motion; its fill as it is selected does the same. `MotionTests.ItemFill_ShouldFadeIn_WhenHovered`, `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `trailblazor.css`
- [x] A hovered chip's text has 4.5:1 contrast in every palette and theme (WCAG 1.4.3). `StateContrastTests.Text_ShouldMeetContrastMinimum_WhenItsChipOrButtonIsHoveredOrPressed`
- [x] An icon in a chip's content lines up with the text beside it. `HeldInTests.Chip_ShouldLineUpAnIconWithItsText_WhenItsContentHasOne`
- [x] `EndIcon` sits after the text. `TbChipTests.Render_ShouldPutTheEndIconAfterTheText_WhenGivenOne`

## Touch

- [x] The remove button is at least 24 pixels across, and a tap on it or the chip is a click. `trailblazor.css`

## Focus

- [x] Removing a chip in a group moves focus to the chip now in its place, or the one before when the last went. `ChipTests.Chip_ShouldPassFocusToTheChipInItsPlace_WhenRemovedWithTheKeyboard`
- [x] Removing the group's last chip moves focus to the group. `ChipTests.Chip_ShouldPassFocusToTheChipInItsPlace_WhenRemovedWithTheKeyboard`
- [x] A chip in a group is still removed when the script that moves focus can't be loaded. `ScriptWaitTests.Chip_ShouldBeRemoved_WhenTheScriptThatMovesFocusCantBeLoaded`
- [x] Focus on the remove button of a filled or selected chip, whose fill would hide the usual ring, shows a ring in the chip's text color on the fill. `FocusRingTests.Ring_ShouldTakeTheTextsColorAndStayOnTheFill_WhenTheFocusedPartHasASolidFill`
- [x] A chip in a group is a list item, and the group is a named list. `TbChipTests.Render_ShouldBeAListOfItems_WhenChipsAreInAGroup`
- [x] The remove button is named for its chip, and a filter chip says whether it's on. `TbChipTests.Click_ShouldAskToBeRemovedWithANamedButton_WhenOnRemoveIsSet`
- [x] Delete and Backspace on a chip that can be removed have their default prevented, so a shortcut of the app's that skips prevented keys doesn't also run. `ChipTests.Chip_ShouldKeepDeleteFromThePagesOwnShortcuts_WhenItCanBeRemoved`, `ChipTests.Chip_ShouldKeepBackspaceFromGoingBack_WhenItCanBeRemoved`
- [x] The chip's text has no spaces or line breaks around it, so a test can compare its `TextContent`. `TbChipTests.Render_ShouldPutNoSpaceAroundItsText_WhenItHasTextOrContent`
- [x] The chip's text runs the way its first letter does, whichever way the page runs. `TbChipTests.Render_ShouldLetTheTextSetItsOwnDirection_WhenCalled`

## Testing helpers

- [x] `Tone` reads a chip's tone. `ToneTests.Tone_ShouldReadAComponentsTone_WhenItHasOne`, `ToneTests.ToneAsync_ShouldReadEachComponentsTone_WhenAskedByItsHelper`
- [x] `IsDisabled` reads whether a chip is disabled. `HelperReadTests.Helpers_ShouldSayWhatIsDisabled_WhenOneOfTwoIs`

## Not applicable

- Arrow keys between chips, as in a tag input: a group is a list of buttons, each its own tab stop, not one composite widget.
- Focus after removing a chip outside a group: it has no group to hand focus to, so removable chips belong in a `TbChipGroup`.
