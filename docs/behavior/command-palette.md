# Command palette

Pattern: [Combobox](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/) in a modal [dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/)

Familiar apps: VS Code's command palette, GitHub's and Linear's Ctrl+K search, Slack's quick switcher

## Keyboard

- [x] Ctrl+K, or ⌘K on Apple devices, opens the palette from anywhere on the page, and pressing it again closes it. `CommandPaletteTests.Shortcut_ShouldOpenThePaletteWithItsSearchFocused_WhenPressedAnywhere`
- [x] The shortcut is left alone when something else already handled the key, while it's held down, and while an input method composes text. `hotkeys.js`, `shortcuts.js`
- [x] The shortcut does nothing while another modal dialog is open, as for every `TbHotkey`. `CommandPaletteTests.Shortcut_ShouldLeaveThePaletteClosed_WhenAnotherModalDialogIsOpen`
- [x] A `TbHotkeysHelp` lists the shortcut. `TbCommandPaletteTests.Shortcut_ShouldBeListedInTheHotkeysHelp_WhenThePaletteHasOne`
- [x] Typing narrows the commands to those whose letters appear in order, best matches first, and the first one is active. `CommandPaletteTests.Keys_ShouldMoveTheActiveCommandAndRunIt_WhenTheArrowsAndEnterArePressed`, `TbCommandPaletteTests.Input_ShouldPutTheBestMatchesFirstAndMarkTheirLetters_WhenTheUserTypes`
- [x] The search ignores case, accents and spaces, and finds an emoji in a command, but not by half of its UTF-16 pair in another emoji. `FuzzyMatchTests.Find_ShouldIgnoreCaseAccentsAndSpaces_WhenGivenAQuery`, `FuzzyMatchTests.Find_ShouldGiveThePlacesOfBothHalves_WhenTheQueryIsAnEmoji`, `FuzzyMatchTests.Find_ShouldReturnNull_WhenTheHalvesOfAnEmojiAreInTwoOthers`
- [x] Down and Up move the active command, skip disabled ones and wrap at the ends. `CommandPaletteTests.Keys_ShouldSkipADisabledCommandAndWrapAround_WhenTheArrowsMovePastIt`
- [x] Enter runs the active command, closes the palette and returns focus to where it was. `CommandPaletteTests.Keys_ShouldMoveTheActiveCommandAndRunIt_WhenTheArrowsAndEnterArePressed`
- [x] Keys typed after the shortcut and before the search box has focus, which takes a few round trips on a slow link, go into the box once it does, Backspace and Enter included. A pointer press, Escape or five seconds without the box getting focus drops them. `SlowLinkCommandPaletteTests.Shortcut_ShouldPutTheKeysTypedWhileItOpensInTheSearch_WhenTheyComeBeforeTheSearchHasFocus`, `command-palette.js`
- [x] Enter pressed while the results are still for an earlier search waits for them, then runs the best match for everything typed. Typing or an arrow key meanwhile drops that Enter, and moving the pointer over the list doesn't change what it runs. `SlowLinkCommandPaletteTests.Enter_ShouldRunTheBestMatchForEverythingTyped_WhenTheResultsAreStillForAnEarlierSearch`, `SlowLinkCommandPaletteTests.Enter_ShouldRunNothing_WhenMoreIsTypedBeforeTheResultsCatchUp`, `CommandPaletteTests.Enter_ShouldRunTheFirstResultForEverythingTyped_WhenPressedBeforeTheAppsSearchFinishes`, `command-palette.js`
- [x] Enter runs the best match in `Items` without waiting for the app's `Search`, since it comes first in the list. With no match in `Items`, it waits for the results and runs the first. `CommandPaletteTests.Enter_ShouldRunAMatchingCommandAtOnce_WhenTheAppsSearchIsStillRunning`, `CommandPaletteTests.Enter_ShouldRunTheFirstResultForEverythingTyped_WhenPressedBeforeTheAppsSearchFinishes`
- [x] Escape closes the palette without running anything and returns focus. `CommandPaletteTests.Escape_ShouldCloseThePaletteAndReturnFocus_WhenPressedInTheSearch`
- [x] Enter goes to an input method while it composes text, not to the list. `command-palette.js`
- [x] Home and End stay with the search box's text. `command-palette.js`

## Search

- [x] The results of the app's `Search` show after the matching `Items`, unfiltered and in the order given, and a result whose group already shows joins the end of it. The matched letters are marked in both. `TbCommandPaletteSearchTests.Search_ShouldAddItsResultsAfterTheMatchingItemsAsGiven_WhenTheUserTypes`
- [x] `Items` are filtered with every key, and `Search` runs once typing pauses for `DebounceDelay`. Until its results are in, the list is `aria-busy`, says "Searching…" under its commands and keeps the earlier search's results. `TbCommandPaletteSearchTests.Search_ShouldRunOnceTypingPausesWithTheItemsFilteredMeanwhile_WhenGivenADelay`, `TbCommandPaletteSearchTests.Search_ShouldDropTheOneBeforeAndKeepItsEarlierResults_WhenMoreIsTyped`
- [x] The command the user moved to, by key or pointer, stays active as the results come in. `CommandPaletteTests.ActiveCommand_ShouldStayActive_WhenTheResultsOfTheAppsSearchComeIn`
- [x] A failed search shows and reads its message under the matching commands and raises `OnSearchFailed`, and typing again searches again. `TbCommandPaletteSearchTests.Search_ShouldSayItFailedUnderTheMatchingItemsAndRaiseOnSearchFailed_WhenItThrows`
- [x] Typing again, clearing the box, choosing a command and closing the palette each cancel the running search. `TbCommandPaletteSearchTests.Search_ShouldDropTheOneBeforeAndKeepItsEarlierResults_WhenMoreIsTyped`, `TbCommandPaletteSearchTests.Search_ShouldStopAndShowEveryCommand_WhenTheTextIsClearedMeanwhile`, `TbCommandPaletteSearchTests.Search_ShouldBeCanceledAndForgotten_WhenACommandIsChosenMeanwhile`, `TbCommandPalette.cs`

## Pointer

- [x] Hovering a command makes it the active one, and focus stays in the search box. `CommandPaletteTests.Click_ShouldRunTheCommandAndKeepFocusInTheSearchUntilThen_WhenAnOptionIsPressed`
- [x] A pointer that rests over the list leaves the active command to the keys when the list scrolls under it: a move that the browser sends for the scroll, with the pointer where it was, is left alone, such as the one WebKit sends a moment after a scroll. `RestingPointerTests.CommandPalette_ShouldLeaveTheActiveOptionToTheKeys_WhenItsListScrollsUnderARestingPointer`
- [x] The pointer's place is kept for each window and each kind of pointer, so a pointer that rests over the list is still known to rest after a move elsewhere: by a finger while the mouse rests, or in another of the app's windows where each window has a pointer of its own, as in a test browser. The lists share the script that keeps it. `resting-pointer.js`, `RestingPointerTests.Autocomplete_ShouldLeaveTheActiveOptionToTheKeys_WhenAnotherPointerMovedInAnotherWindowSince`
- [x] Clicking a command runs it and closes the palette. `CommandPaletteTests.Click_ShouldRunTheCommandAndKeepFocusInTheSearchUntilThen_WhenAnOptionIsPressed`
- [x] Clicking a disabled command, or the message shown when nothing matches, does nothing. `TbCommandPaletteTests.Click_ShouldDoNothing_WhenTheCommandIsDisabled`
- [x] Clicking the backdrop closes the palette, as does Escape, even when the app turns off `DismissOnBackdrop` and `DismissOnEscape` for its dialogs, since the palette has no close button. `dialog.js`, `TbCommandPaletteTests.Open_ShouldCloseOnEscapeAndTheBackdrop_WhenTheAppTurnsBothOffForItsDialogs`

## Touch

- [x] A tap on a command runs it through the same click handler, in Chromium and Firefox. `TouchTests.CommandPalette_ShouldRunACommand_WhenItIsTapped`

## Focus

- [x] Opening moves focus to the search box, which starts empty each time. `CommandPaletteTests.Shortcut_ShouldOpenThePaletteWithItsSearchFocused_WhenPressedAnywhere`, `TbCommandPaletteTests.Open_ShouldStartWithAnEmptySearch_WhenOpenedAgain`
- [x] The palette closes before `OnChoose` runs, so a dialog the command opens returns focus to where the user was, not to the closed palette. `TbCommandPaletteTests.Click_ShouldCloseTheDialogThenRaiseOnChooseAndGoToItsPage_WhenACommandIsChosen`
- [x] Focus is trapped in the palette while it's open, as in any modal dialog. `dialog.js`
- [x] In forced colors, the palette has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the active command keeps its outline. `CommandPaletteTests.ActiveCommand_ShouldKeepItsOutline_WhenColorsAreForced`
- [x] With reduced motion, nothing on it moves: its transitions and animations take no time, apart from an animation that only fades. `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`, `AccessibilityStatusTests.Stylesheet_ShouldOverrideEveryOtherDuration_WhenMotionIsReduced`
- [x] When nothing matches, the message describes the list instead of being an option, so screen readers don't hear a disabled option and a test counting options gets none. `TbCommandPaletteTests.Input_ShouldAnnounceOnlyANewCountAndShowWhenNothingMatches_WhenTheUserTypes`
- [x] With the app's `Search`, a new number of results is read out once they're all in, and a search still running after half a second says "Searching…". After the box is cleared or the palette is opened again, the number is read out even if it's the same as before. `TbCommandPaletteSearchTests.Search_ShouldReadOutItsCountAgain_WhenTheTextWasClearedOrThePaletteClosedSince`, `TbCommandPaletteSearchTests.Search_ShouldSaySearching_WhenItTakesLongerThanHalfASecond`

## Telemetry

- [x] With a `TelemetryName`, each opening counts `open`, by its shortcut or from code, and each command run counts `choose` with its input. A closed palette counts only `trailblazor.control.shown`, and one that starts open counts once the page is interactive. `TelemetryNameTests.CommandPalette_ShouldCountNoOpening_WhenThePageIsStillPrerendering`, `TelemetryNameTests.CommandPalette_ShouldCountEachOpeningAndChoiceWithItsInput_WhenItHasATelemetryName`
- [x] With a `TelemetryName`, a search records how long it took, and one that fails is counted and logged, without what was typed. `LoadDurationTests.CommandPalette_ShouldRecordHowLongItsSearchTook_WhenTheUserTypes`, `LoadFailureTests.CommandPalette_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows`

## Testing helpers

- [x] `ChooseAsync` finds a command that an `ItemTemplate` draws by its item's text, which `data-text` holds, when no option has that whole name. `TemplatedOptionTests.CommandPalette_ShouldRunACommandByItsItemText_WhenATemplateDrawsIt`, `TemplatedOptionsTests.ChooseAsync_ShouldChooseAnOptionByItsItemsText_WhenATemplateOrColumnsDrawIt`
- [x] The shortcut's hotkey counts its press in `data-commits` once the app's `OpenChanged` has finished, and Playwright's `OpenAsync` waits for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`

## Not applicable

- Telling a browser's own move from the user's before the pointer has really moved in the window: the library learns the pointer's place from its real moves, so the first move a kind of pointer makes in a window counts as the user's, whoever sent it. The move's own `movementX` and `movementY` don't help: the test browsers report zero for real moves too.
- Opening the list with Down or Alt+Down: the results always show while the palette is open.
- A value kept in the box after choosing: a palette runs a command, so it closes instead.
