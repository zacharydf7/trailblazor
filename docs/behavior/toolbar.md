# Toolbar

Pattern: [Toolbar](https://www.w3.org/WAI/ARIA/apg/patterns/toolbar/)

Familiar apps: Google Docs' toolbar and its overflow menu, the editor actions in VS Code

## Keyboard

- [x] Tab enters and Shift+Tab leaves in one stop. `ToolbarTests.Toolbar_ShouldBeOneTabStop_WhenTabbedThrough`
- [x] Left and Right move across every control, toggle group items included, and Home and End go to the first and last. `ToolbarTests.Toolbar_ShouldMoveAcrossEveryControlWithTheArrows_WhenControlsAreNested`
- [x] The arrows wrap at the ends, and Left and Right swap in right-to-left text. `roving-focus.js`
- [x] A vertical toolbar moves with Up and Down. `ToolbarTests.Toolbar_ShouldMoveWithUpAndDown_WhenVertical`
- [x] The arrows skip buttons moved into the menu and reach the More button. `ToolbarTests.Toolbar_ShouldSkipMovedButtonsAndReachTheMoreButton_WhenUsingTheArrows`
- [x] The arrows skip disabled controls. `roving-focus.js`
- [x] A text field keeps its own arrows, Home and End. `ToolbarTests.Toolbar_ShouldLeaveTheArrowsToATextField_WhenItHasFocus`
- [x] Alt, Ctrl or Cmd with an arrow stays with the browser, on a menu button too. `ToolbarTests.Toolbar_ShouldLeaveTheKeysToTheBrowser_WhenAltCtrlOrCmdIsHeldOnItsMenuButton`
- [x] Escape closes the More menu and returns focus to its button. `MenuTests.Menu_ShouldCloseAndRefocusTheTrigger_WhenEscapeIsPressed`
- [x] The arrows reach a `TbSelect`, and it isn't a second tab stop. A turned-off select stays out. `ToolbarTests.Toolbar_ShouldReachASelectWithTheArrowsAsOneTabStop_WhenItHoldsOne`, `ToolbarTests.Toolbar_ShouldSkipATurnedOffSelect_WhenTheArrowsMove`, `ToolbarTests.Select_ShouldKeepItsOwnKeys_WhenInAToolbar`
- [x] The arrows reach a `FocusableWhenDisabled` button, even one with an `Href`, so a keyboard user can find it and learn why it's off. They skip one that's simply disabled, and a link that turned off while shown. `ToolbarTests.Toolbar_ShouldReachButtonsAndLinksKeptFocusable_WhenTheyreOff`, `ToolbarTests.Toolbar_ShouldSkipLinksThatAreOff_WhenOneStartsOffAndOneTurnsOff`
- [x] A disabled button with a `DisabledReason` stays reachable and is described by the reason. An icon-only one shows its name and the reason in one tooltip, and in the overflow menu the reason is the item's description. `DisabledReasonTests.Render_ShouldShowOneTooltipWithTheNameAndTheReason_WhenAToolbarIconButtonIsDisabledWithAReason`, `DisabledReasonTests.Overflow_ShouldShowTheReasonAsTheItemsDescription_WhenADisabledToolbarButtonMovesIntoTheMenu`
- [x] A link that turns off gives up the tab stop, and one that becomes focusable while off doesn't add another. `ToolbarTests.Toolbar_ShouldKeepOneTabStop_WhenTheLinkHoldingItTurnsOff`, `ToolbarTests.Toolbar_ShouldKeepOneTabStop_WhenALinkBecomesFocusableWhileOff`
- [x] A link that turns off while the toolbar is hidden gives up the tab stop once the toolbar shows again, in a vertical toolbar too. `ToolbarTests.Toolbar_ShouldKeepOneTabStop_WhenTheLinkHoldingItTurnsOffWhileHidden`
- [x] A `Loading` link that turns back on doesn't add a tab stop. `ToolbarTests.Toolbar_ShouldKeepOneTabStop_WhenABusyLinkTurnsBackOn`
- [x] A hidden toolbar keeps its tab stop through a change inside it. `ToolbarTests.Toolbar_ShouldKeepItsTabStop_WhenSomethingChangesWhileItsHidden`
- [x] A select that turns off while focused keeps focus. `ToolbarTests.Toolbar_ShouldKeepFocusOnASelect_WhenItTurnsOffWhileFocused`
- [x] The arrows keep working from a button that turned `Loading` while focused, and the tab stop stays on it. `ToolbarTests.Toolbar_ShouldKeepItsKeysAndTabStop_WhenTheFocusedButtonTurnsLoading`

## Pointer

- [x] A toolbar made `Vertical` after the page is interactive brings its moved buttons back and stops moving them, and one made horizontal again starts moving them. `LiveOptionsTests.Toolbar_ShouldShowItsMovedButtonsAndThenMoveThemAgain_WhenItTurnsVerticalAndBack`, `TbToolbarTests.Vertical_ShouldAttachAgainWithoutAndThenWithOverflow_WhenItTurnsOnAndOff`
- [x] A click on a toolbar button runs `OnClick`, and is ignored while the button's last click is still running, as with `TbButton`, unless `BusyWhileRunning` is false. `TbToolbarButton.razor`, `TbButtonBusyTests.Click_ShouldCallOnClickOnce_WhenClickedTwiceWhileTheHandlerRuns`
- [x] When it narrows, the last buttons move into the More menu, still work, and move back when it widens. `ToolbarTests.Toolbar_ShouldMoveButtonsIntoTheMoreMenuAndBack_WhenItNarrowsAndWidens`
- [x] A button stays on the toolbar while it fits beside the More button without reaching into the toolbar's padding, and moves when the toolbar is a pixel narrower, in every browser and in either direction of text. `ToolbarTests.Toolbar_ShouldKeepEveryButtonThatFitsBesideItsMenu_WhenItIsJustWideEnoughForThem`
- [x] The More menu keeps each button's icon, disabled state and order. `TbToolbarTests.Overflow_ShouldGiveTheMenuItemsTheButtonsIconsAndStateInTheOrderReported_WhenButtonsMove`
- [x] A toggle button, with `@bind-Pressed`, says whether it's on with `aria-pressed`. Moved into the More menu, it's a checkbox item that keeps its description, shortcut and reason, and raises `PressedChanged` and then `OnClick`. `TbToolbarTests.Button_ShouldTurnOnAndOff_WhenItIsAToggle`, `TbToolbarTests.Overflow_ShouldTurnAToggleIntoACheckboxItem_WhenItMoves`, `TbToolbarTests.Overflow_ShouldTurnTheToggleOnAndRunItsHandlers_WhenItsItemIsChosen`
- [x] A moved button's menu item follows its text. `TbToolbarTests.Overflow_ShouldFollowAMovedButtonsText_WhenTheButtonRendersOnItsOwn`
- [x] A `TbToolbarSeparator` that moves becomes a menu line, but only between two items. `TbToolbarTests.Overflow_ShouldTurnSeparatorsIntoMenuLinesBetweenItems_WhenTheyMoveWithTheButtons`
- [x] Resting on an icon button shows its text in a tooltip, and a click doesn't leave it open. `tooltip.js`
- [x] A button's `Tone` colors it and its item in the More menu, and takes the place of the tone of a button group around it. `TbToolbarTests.Tone_ShouldColorTheButtonAndItsMenuItem_WhenSet`, `TbToolbarTests.Tone_ShouldTakeThePlaceOfTheGroups_WhenTheButtonHasItsOwn`

## Touch

- [x] A tap presses a button or opens the More menu through the same click a mouse sends. `TbToolbarButton.razor`
- [x] The toolbar's `Size` sizes its toolbar buttons and More button, and each size steps with density, keeping a small button at least 24px high. A button's own `Size` wins. `TbToolbarTests.Render_ShouldKeepAButtonsOwnSize_WhenTheToolbarHasAnother`, `SizeTests.Size_ShouldStepThePartsHeightWithDensity_WhenSmallMediumOrLarge`
- [x] A tap doesn't leave an icon button's tooltip open, since the press hides it and cancels its timer. `tooltip.js`
- [x] A finger held on an icon button for half a second shows its name, and that press doesn't press the button. `tooltip.js`

## Focus

- [x] A button's `Description` and `Shortcut` show in its tooltip on focus, the keys beside the name and the description under it, while screen readers hear the description as the button's description and the keys through `aria-keyshortcuts`. A text button shows its name in a tooltip only with one of them, and while the button is off its reason takes the description's place. Its item in the overflow menu carries both. `ToolbarTests.Toolbar_ShouldShowAButtonsKeysAndDescriptionAndTellScreenReaders_WhenItHasThem`, `TbToolbarTests.Render_ShouldShowTheKeysAndDescriptionInTheTooltipAndTellScreenReaders_WhenAButtonHasThem`, `TbToolbarTests.Render_ShouldPutTheReasonInTheDescriptionsPlace_WhenTheButtonIsOffWithAReason`, `TbToolbarTests.Render_ShouldShowATextButtonsTooltip_WhenItHasADescriptionOrKeys`, `TbToolbarTests.Overflow_ShouldCarryTheDescriptionAndKeysOver_WhenAButtonMoves`
- [x] The tab stop stays on the last focused control, which a click also moves it to, and is still there after the toolbar is hidden and shown again. `ToolbarTests.Toolbar_ShouldKeepTheTabStopOnTheLastFocusedControl_WhenHiddenAndShownAgain`
- [x] It stays one tab stop when a toggle group inside changes from outside. `ToolbarTests.Toolbar_ShouldKeepOneTabStop_WhenAToggleGroupInsideItChangesFromOutside`
- [x] Controls in a popup inside the toolbar aren't part of its keys. `ToolbarTests.ToggleGroup_ShouldKeepItsOwnKeys_WhenInAPopupInsideAToolbar`
- [x] Keyboard focus on an icon button shows its text, which isn't read twice. `ToolbarTests.Toolbar_ShouldNotDescribeAnIconButtonByItsOwnName_WhenItsTooltipRepeatsIt`
- [x] When the focused button moves into the More menu, or the More button goes away as the toolbar widens, focus moves to a control still in view. `ToolbarTests.Toolbar_ShouldMoveFocusToItsMenu_WhenTheFocusedButtonMovesIntoIt`, `ToolbarTests.Toolbar_ShouldMoveFocusToItsLastControl_WhenItsFocusedMenuGoesAway`
- [x] In forced colors, each button keeps a border. `ForcedColorsTests.Example_ShouldDrawABorderAroundEachButtonAndSurface_WhenColorsAreForced`

## Testing helpers

- [x] The testing helpers say whether a button is disabled, even one that has moved into the overflow menu. `HelperReadTests.Helpers_ShouldSayWhatIsDisabled_WhenOneOfTwoIs`

## Not applicable

- Up and Down moving on from a vertical toolbar's menu button: they open the menu, and Escape comes back to the button.
- Keeping plain disabled controls focusable: the pattern allows it, but a native disabled button can't take focus, so the arrows skip them.
- Moving other content into the menu: only a `TbToolbarButton` and a `TbToolbarSeparator` move, since a toggle group or a field has no menu item form.
- Overflow in a vertical toolbar: it grows with its content.
