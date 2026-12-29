# Command palette

Pattern: [Combobox](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/) in a modal [dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/)

Familiar apps: VS Code's command palette, GitHub's and Linear's Ctrl+K search, Slack's quick switcher

## Keyboard

- [x] Ctrl+K, or ⌘K on Apple devices, opens the palette from anywhere on the page, and pressing it again closes it. `CommandPaletteTests.Shortcut_ShouldOpenThePaletteWithItsSearchFocused_WhenPressedAnywhere`
- [x] The shortcut is left alone when something else already handled the key, while it's held down, and while an input method composes text. `hotkeys.js`, `shortcuts.js`
- [x] The shortcut does nothing while another modal dialog is open, as for every `TbHotkey`. `CommandPaletteTests.Shortcut_ShouldLeaveThePaletteClosed_WhenAnotherModalDialogIsOpen`
- [x] A `TbHotkeysHelp` lists the shortcut. `TbCommandPaletteTests.Shortcut_ShouldBeListedInTheHotkeysHelp_WhenThePaletteHasOne`
- [x] Typing narrows the commands to those whose letters appear in order, best matches first, and the first one is active. `CommandPaletteTests.Keys_ShouldMoveTheActiveCommandAndRunIt_WhenTheArrowsAndEnterArePressed`, `TbCommandPaletteTests.Input_ShouldPutTheBestMatchesFirstAndMarkTheirLetters_WhenTheUserTypes`
- [x] The search ignores case, accents and spaces, and finds an emoji in a command. `FuzzyMatchTests.Find_ShouldIgnoreCaseAccentsAndSpaces_WhenGivenAQuery`, `FuzzyMatchTests.Find_ShouldGiveThePlacesOfBothHalves_WhenTheQueryIsAnEmoji`
- [x] Down and Up move the active command, skip disabled ones and wrap at the ends. `CommandPaletteTests.Keys_ShouldSkipADisabledCommandAndWrapAround_WhenTheArrowsMovePastIt`
- [x] Enter runs the active command, closes the palette and returns focus to where it was. `CommandPaletteTests.Keys_ShouldMoveTheActiveCommandAndRunIt_WhenTheArrowsAndEnterArePressed`
- [x] Keys typed after the shortcut and before the search box has focus, which takes a few round trips on a slow link, go into the box once it does, Backspace and Enter included. A pointer press, Escape or five seconds without the box getting focus drops them. `SlowLinkCommandPaletteTests.Shortcut_ShouldPutTheKeysTypedWhileItOpensInTheSearch_WhenTheyComeBeforeTheSearchHasFocus`, `command-palette.js`
- [x] Enter pressed while the results are still for an earlier search waits for them, then runs the best match for everything typed. Typing or an arrow key meanwhile drops that Enter. `SlowLinkCommandPaletteTests.Enter_ShouldRunTheBestMatchForEverythingTyped_WhenTheResultsAreStillForAnEarlierSearch`, `SlowLinkCommandPaletteTests.Enter_ShouldRunNothing_WhenMoreIsTypedBeforeTheResultsCatchUp`, `command-palette.js`
- [x] Escape closes the palette without running anything and returns focus. `CommandPaletteTests.Escape_ShouldCloseThePaletteAndReturnFocus_WhenPressedInTheSearch`
- [x] Enter goes to an input method while it composes text, not to the list. `command-palette.js`
- [x] Home and End stay with the search box's text. `command-palette.js`

## Pointer

- [x] Hovering a command makes it the active one, and focus stays in the search box. `CommandPaletteTests.Click_ShouldRunTheCommandAndKeepFocusInTheSearchUntilThen_WhenAnOptionIsPressed`
- [x] A pointer that rests over the list leaves the active command to the keys when the list scrolls under it: a move that the browser sends for the scroll, with the pointer where it was, is left alone, such as the one WebKit sends a moment after a scroll. `RestingPointerTests.CommandPalette_ShouldLeaveTheActiveOptionToTheKeys_WhenItsListScrollsUnderARestingPointer`
- [x] The pointer's place is kept for each window and each kind of pointer, so a pointer that rests over the list is still known to rest after a move elsewhere: by a finger while the mouse rests, or in another of the app's windows where each window has a pointer of its own, as in a test browser. The lists share the script that keeps it. `resting-pointer.js`, `RestingPointerTests.Autocomplete_ShouldLeaveTheActiveOptionToTheKeys_WhenAnotherPointerMovedInAnotherWindowSince`
- [x] Clicking a command runs it and closes the palette. `CommandPaletteTests.Click_ShouldRunTheCommandAndKeepFocusInTheSearchUntilThen_WhenAnOptionIsPressed`
- [x] Clicking a disabled command, or the message shown when nothing matches, does nothing. `TbCommandPaletteTests.Click_ShouldDoNothing_WhenTheCommandIsDisabled`
- [x] Clicking the backdrop closes the palette, as does Escape, even when the app turns off `DismissOnBackdrop` and `DismissOnEscape` for its dialogs, since the palette has no close button. `dialog.js`, `TbCommandPaletteTests.Open_ShouldCloseOnEscapeAndTheBackdrop_WhenTheAppTurnsBothOffForItsDialogs`

## Touch

- [ ] A tap on a command runs it through the same click handler. UNCONFIRMED

## Focus

- [x] Opening moves focus to the search box, which starts empty each time. `CommandPaletteTests.Shortcut_ShouldOpenThePaletteWithItsSearchFocused_WhenPressedAnywhere`, `TbCommandPaletteTests.Open_ShouldStartWithAnEmptySearch_WhenOpenedAgain`
- [x] The palette closes before `OnChoose` runs, so a dialog the command opens returns focus to where the user was, not to the closed palette. `TbCommandPaletteTests.Click_ShouldCloseTheDialogThenRaiseOnChooseAndGoToItsPage_WhenACommandIsChosen`
- [x] Focus is trapped in the palette while it's open, as in any modal dialog. `dialog.js`
- [x] In forced colors, the palette has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the active command keeps its outline. `CommandPaletteTests.ActiveCommand_ShouldKeepItsOutline_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`
- [x] When nothing matches, the message describes the list instead of being an option, so screen readers don't hear a disabled option and a test counting options gets none. `TbCommandPaletteTests.Input_ShouldAnnounceOnlyANewCountAndShowWhenNothingMatches_WhenTheUserTypes`

## Testing helpers

- [x] `ChooseAsync` finds a command that an `ItemTemplate` draws by its item's text, which `data-text` holds, when no option has that whole name. `TemplatedOptionTests.CommandPalette_ShouldRunACommandByItsItemText_WhenATemplateDrawsIt`, `TemplatedOptionsTests.ChooseAsync_ShouldChooseAnOptionByItsItemsText_WhenATemplateOrColumnsDrawIt`
- [x] The shortcut's hotkey counts its press in `data-commits` once the app's `OpenChanged` has finished, and Playwright's `OpenAsync` waits for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`

## Not applicable

- Telling a browser's own move from the user's before the pointer has really moved in the window: the library learns the pointer's place from its real moves, so the first move a kind of pointer makes in a window counts as the user's, whoever sent it. The move's own `movementX` and `movementY` don't help: the test browsers report zero for real moves too.
- Opening the list with Down or Alt+Down: the results always show while the palette is open.
- A value kept in the box after choosing: a palette runs a command, so it closes instead.
