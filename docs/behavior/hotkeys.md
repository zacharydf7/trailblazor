# Hotkeys

Pattern: none; WAI-ARIA describes keyboard shortcuts in its [developing a keyboard interface](https://www.w3.org/WAI/ARIA/apg/practices/keyboard-interface/) practice

Familiar apps: Gmail's and GitHub's shortcuts with their "?" list, VS Code's keybindings

## Keyboard

- [x] A hotkey's keys run it anywhere on the page, and the browser's own action for them doesn't happen. `HotkeysTests.Hotkey_ShouldFireAndPreventTheBrowsersAction_WhenItsKeysArePressedOnThePage`
- [x] Mod is ⌘ on Apple devices and Ctrl elsewhere, and Space and other keys that aren't letters work too. `HotkeysTests.Hotkey_ShouldFire_WhenItsKeyIsSpace`
- [x] A character key hotkey, a key people type without Mod, Ctrl, Alt or Meta, must be allowed, and never fires while someone types in a field; a named key such as Escape needs no opt-in and fires in a field. `HotkeysTests.ParentHotkey_ShouldFireANamedKeyInsideAField_WhenFocusIsInIt`, `TbHotkeyTests.Render_ShouldThrow_WhenTheKeysCantBeReadOrAreACharacterKeyNotAllowed`, `HotkeysTests.CharacterKey_ShouldFireOnThePageButNotInAField_WhenAllowed`
- [x] At build time, analyzer rule TB014 reports keys written as text that the hotkey can't read, or that are a key people type without `AllowCharacterKey`. `ComponentAnalyzerTests.ComponentAnalyzer_ShouldReportHotkeyKeys_WhenTheyCantBeReadOrAreACharacterKeyNotAllowed`, `ComponentAnalyzerTests.ComponentAnalyzer_ShouldReportNothing_WhenACharacterKeyMayBeAllowed`
- [x] At build time, analyzer rule TB021 warns about keys Chrome and Edge keep for their tabs and windows, and TB022, a suggestion, points out keys that type a character with AltGr or that a screen reader or Firefox uses. `ComponentAnalyzerTests.ComponentAnalyzer_ShouldReportEachAlternateOfAHotkey_WhenTheBrowserKeepsIt`, `ComponentAnalyzerTests.ComponentAnalyzer_ShouldSuggestOtherKeys_WhenAHotkeysKeysDoNotWorkForEveryone`
- [x] Each of a hotkey's alternate keys, separated by spaces, runs it, and keys that can't be read, alternates included, throw an error naming the first alternate that can't be read. `HotkeysTests.Hotkey_ShouldFireForEachAlternate_WhenItHasSeveralKeys`, `TbHotkeyTests.Render_ShouldThrow_WhenTheKeysCantBeReadOrAreACharacterKeyNotAllowed`
- [x] A disabled hotkey leaves its keys to the page. `HotkeysTests.Hotkey_ShouldLeaveTheKeysAlone_WhenDisabledAndFireOnceEnabled`
- [x] A `Parent` hotkey fires only with focus inside its element, and there it wins over a page hotkey with the same keys, even one deeper in the page. `HotkeysTests.ParentHotkey_ShouldWinInsideItsElementAndNotFireOutside_WhenItsKeysArePressed`
- [x] While a modal dialog is open, in the top layer or on the page layer, only the hotkeys inside it fire; with one modal over another, only the front one's hotkeys fire, whichever comes first in the document. `HotkeysTests.Hotkey_ShouldFireOnlyInsideTheDialog_WhenAModalDialogIsOpen`, `HotkeysTests.Hotkey_ShouldFireOnlyInTheTopLayerModal_WhenItOpensOverAPageLayerOne`, `HotkeysTests.Hotkey_ShouldFireOnlyInTheFrontModal_WhenOneOpensOverAnotherOnThePageLayer`
- [x] A modal that has started to close stops counting, so the page's hotkeys work while it fades out. `HotkeysTests.Hotkey_ShouldFireOnThePage_WhenAPageLayerModalIsFadingOut`
- [x] While focus is in a non-modal dialog, a page hotkey or `Parent` hotkey outside it doesn't fire, and a `Parent` hotkey inside it does. `HotkeysTests.PageHotkey_ShouldYieldToTheDialog_WhenFocusIsInANonModalDialog`, `HotkeysTests.ParentHotkey_ShouldYieldToTheDialog_WhenFocusIsInANonModalDialogInsideItsElement`
- [x] In a field people type in, a slider or a radio button, a page hotkey on Backspace, Delete, Insert, Enter, an arrow key, Home, End, Page Up or Page Down, without Ctrl, Alt or Meta, leaves the key to the control; Escape and function keys such as F2 still fire there. `HotkeysTests.PageHotkey_ShouldLeaveAnEditingKeyToTheField_WhenFocusIsInAField`, `HotkeysTests.PageHotkey_ShouldLeaveTheArrowKeysToASlider_WhenFocusIsOnIt`, `HotkeysTests.PageHotkey_ShouldFireInAField_WhenItsKeyIsAFunctionKey`
- [x] In a field people type in, a page hotkey also gives way to the field for undo, redo, cut, copy, paste, select all and the modified keys that move or delete by a word or a line, which differ on Apple devices; Mod+K and Mod+Enter still fire there. `HotkeysTests.PageHotkey_ShouldLeaveUndoToTheField_WhenFocusIsInAField`, `HotkeysTests.PageHotkey_ShouldLeaveAFieldOnlyTheKeysThatEditText_WhenFocusIsInIt`
- [x] A page hotkey on Enter or Space, alone or with Shift, leaves the key to a focused control that the key presses, such as a button or, for Enter, a link. Where the key does nothing, as with Space on a slider or Enter on a checkbox, the hotkey fires. `HotkeysTests.PageHotkey_ShouldLeaveEnterAndSpaceToAControlTheyPress_WhenItHasTheFocus`, `HotkeysTests.PageHotkey_ShouldFireOnEnterAndSpace_WhenTheFocusedControlDoesNothingWithThem`
- [x] With `AllowEditingKey`, a page hotkey takes an editing key from a field, and Enter or Space from a control they press. `HotkeysTests.PageHotkey_ShouldTakeAnEditingKeyFromAField_WhenItAllowsOne`, `HotkeysTests.PageHotkey_ShouldTakeSpaceFromAButton_WhenItAllowsAnEditingKey`
- [x] With `IgnoreInTextFields`, a hotkey doesn't fire while focus is in a field people type in, such as a text field or a rich text editor, and leaves its keys to the field; other hotkeys still fire there. `HotkeysTests.PageHotkey_ShouldFireOnlyOutsideFieldsPeopleTypeIn_WhenItIgnoresTextFields`, `TbHotkeyTests.Render_ShouldMarkTheHotkeyForItsScript_WhenGivenIgnoreInTextFields`
- [x] While focus is in an element marked `data-tb-own-hotkeys`, only the hotkeys inside it fire. `HotkeysTests.PageHotkey_ShouldStayOutOfARegion_WhenItKeepsItsOwnHotkeysAndHasTheFocus`
- [x] While a blocking focus scope is in force, the hotkeys in what it holds don't fire, those in the app's other windows included, and the scope's own do. `BlockingScopeTests.Scope_ShouldStopTheHotkeysOutsideIt_WhenItBlocks`, `BlockingScopeTests.Scope_ShouldStopTheHotkeysOfTheAppsOtherWindows_WhenItBlocks`
- [x] With a dock panel in a browser window of its own, a hotkey pressed in another window than the one a modal is in doesn't fire: the key only brings the modal there. `DockManagerPopOutDialogTests.Hotkey_ShouldNotFire_WhenItIsPressedInAnotherWindowThanTheOneAModalIsIn`
- [x] The help's keys open the list of hotkeys, and the same keys close it from inside. Mod shows as ⌘ on Apple devices and Ctrl elsewhere. `HotkeysTests.Help_ShouldListTheHotkeysByGroupAndClose_WhenItsKeyIsPressedTwice`
- [x] Keys held down fire a hotkey once, and their repeats don't reach the browser either, so a held arrow doesn't scroll the page. `HotkeysTests.Hotkey_ShouldFireOnceAndKeepItsRepeatsFromTheBrowser_WhenItsKeyIsHeld`
- [x] A hotkey pressed in a field that's waiting for typing to pause runs after the field has sent its text. `TextFieldTests.TextField_ShouldUpdateBeforeTheHotkeysPress_WhenOneIsPressedDuringTheDelay`
- [x] Keys pressed while composing text in an input method fire nothing. `shortcuts.js`
- [x] When Blazor resumes the page on a new circuit, a key fires its hotkey once, and a hotkey in a part that runs in WebAssembly goes on working. `ResumeTests.Hotkey_ShouldFireOnceInEachPart_WhenThePageResumesWithOnePartInWebAssembly`

## Pointer

- [x] The help keeps its close button when the app turns off `Dialogs.CloseButton`, since it has no other button to close it. `TbHotkeyTests.Help_ShouldKeepItsCloseButton_WhenTheAppTurnsItOffForItsDialogs`
Nothing of its own: hotkeys are keys, and their actions need a button or menu item of their own.

## Touch

Nothing of its own: hotkeys are keys, and their actions need a button or menu item of their own.

## Focus

- [x] The help lists a hotkey's alternates in one row, and a `TbHotkeyEntry`'s keys under its group, though the entry never fires. Both testing packages read the rows. `TbHotkeyTests.Help_ShouldListAlternatesInOneRowAndEntriesThatNeverFire_WhenOpen`, `HotkeysTests.Help_ShouldListTheHotkeysByGroupAndClose_WhenItsKeyIsPressedTwice`
- [x] The help lists each described hotkey that isn't disabled under its group, with the ones that have no group first. `TbHotkeyTests.Help_ShouldListTheDescribedHotkeysThatFireByGroup_WhenOpen`
- [x] A help with more than 14 hotkeys and entries, in two or more groups, opens in an extra large dialog, unless the app's own size for dialogs is as large, and shows the groups in two columns, in order and each in one piece, or in one column where the window is narrow. The descriptions line up from group to group, a combination of three keys fits on one line, and longer ones wrap inside their column. `HotkeysTests.Help_ShouldLineItsGroupsUpInAsManyColumnsAsFit_WhenTheListIsLong`, `HotkeysTests.Help_ShouldKeepThreeKeysOnOneLine_WhenTheListIsLong`, `TbHotkeyTests.Help_ShouldOpenExtraLarge_WhenItListsManyHotkeysInSeveralGroups`, `TbHotkeyTests.Help_ShouldKeepTheAppsDialogSize_WhenItIsAsLargeAlready`

## Not applicable

- Sequences such as "g then t": each of a hotkey's keys is one combination, pressed together.
- Letting people change the keys: the app sets `Keys`, so it can offer that with a setting.
