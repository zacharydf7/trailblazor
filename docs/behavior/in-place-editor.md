# In-place editor

Pattern: [Button](https://www.w3.org/WAI/ARIA/apg/patterns/button/) for the value, then the editor's own field

Familiar apps: the editable titles and fields in Jira, Trello and Notion

## Keyboard

- [x] Enter or Space on the value shows the editor and moves focus to its first control. `InPlaceEditorTests.InPlaceEditor_ShouldEditWithTheKeyboard_WhenEnterAndEscapeArePressed`
- [x] Enter in the editor saves and focus goes back to the value. `InPlaceEditorTests.InPlaceEditor_ShouldEditWithTheKeyboard_WhenEnterAndEscapeArePressed`
- [x] When `OnSave` takes a while and the user moves on meanwhile, focus stays where they put it once the save ends; otherwise it goes to the value, even when the save came from Enter on the Save button. A slow check that refuses the draft leaves focus alone the same way. `SlowSaveTests.InPlaceEditor_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenItsSaveEnds`, `SlowSaveTests.InPlaceEditor_ShouldGiveFocusToItsValue_WhenASaveFromItsButtonEnds`, `SlowSaveTests.InPlaceEditor_ShouldLeaveFocusInTheFieldTheUserMovedTo_WhenASlowCheckRefusesTheDraft`
- [x] Escape in the editor throws the draft away and focus goes back to the value. `InPlaceEditorTests.InPlaceEditor_ShouldEditWithTheKeyboard_WhenEnterAndEscapeArePressed`
- [x] Enter and Escape don't reach a form or dialog around the editor. `InPlaceEditorTests.InPlaceEditor_ShouldKeepEnterFromTheFormAroundIt_WhenSaving`, `InPlaceEditorTests.InPlaceEditor_ShouldEditWithTheKeyboard_WhenEnterAndEscapeArePressed`
- [x] Enter with a draft a field rejects, such as an empty required field or a number it can't read, keeps the editor open with focus in the field. `InPlaceEditorTests.InPlaceEditor_ShouldKeepFocusInTheField_WhenEnterSavesADraftItRejects`, `TbInPlaceEditorTests.SaveAsync_ShouldKeepTheEditorOpen_WhenARequiredFieldIsEmpty`, `TbInPlaceEditorTests.SaveAsync_ShouldKeepTheEditorOpen_WhenTheNumberFieldHoldsTextItCantRead`
- [x] Enter and Escape are ignored while the app's save runs. `TbInPlaceEditorTests.SaveAsync_ShouldIgnoreAnotherSaveOrCancel_WhenOnSaveIsStillRunning`

## Pointer

- [x] Clicking the value shows the editor; the save and cancel buttons save or throw the draft away. `TbInPlaceEditorTests.SaveAsync_ShouldSetTheValueToTheDraft_WhenPressed`, `TbInPlaceEditorTests.CancelAsync_ShouldKeepTheValue_WhenPressed`
- [x] Clicking the value moves focus to the editor's field even where a grid cell or a tree row keeps its controls out of the tab order, including a tree row in a browser that doesn't focus a clicked button, as Safari and Firefox on macOS don't. Focus goes to the field's text entry, not to a button the field keeps out of Tab, such as a number field's step button. `InPlaceEditorTests.InPlaceEditor_ShouldFocusTheInputAndTabToSave_WhenANumberIsClickedInAGridCell`, `TreeViewTests.ItemEnd_ShouldFocusTheField_WhenAnInPlaceEditorIsClickedInAnotherRowWhereButtonsTakeNoFocus`, `TreeViewTests.ItemEnd_ShouldFocusTheInputAndTabPastTheStepButtons_WhenANumbersEditorIsClickedInAnotherRow`
- [x] A disabled editor shows its value without letting it be edited. `TbInPlaceEditorTests.Render_ShouldNotEdit_WhenDisabled`
- [x] `Editing` opens and closes the editor from code, or starts it open, and follows the user's edits, saves and cancels. `TbInPlaceEditorTests.Editing_ShouldOpenAndCloseTheEditor_WhenTheAppChangesIt`, `TbInPlaceEditorTests.Editing_ShouldFollowTheUser_WhenTheyEditSaveAndCancel`, `TbInPlaceEditorTests.Editing_ShouldStartOpenWithFocusAndStayClosedOnceCanceled_WhenSetFromTheStart`
- [x] Code can't open a disabled editor, or close one whose save is running; the bound `Editing` is set back. `TbInPlaceEditorTests.Editing_ShouldBeSetBack_WhenTheEditorIsDisabled`, `TbInPlaceEditorTests.Editing_ShouldBeSetBackUntilTheSaveFinishes_WhenTheAppClosesTheEditorDuringOnSave`
- [x] A second edit started while the app still handles the first one's value stays open. `TbInPlaceEditorTests.Editing_ShouldKeepASecondEditOpen_WhenItStartsWhileTheFirstOnesValueChangedStillRuns`
- [x] In a tree row's end, the label and value stay on one line, cut short with an ellipsis, and the value's hover box stops at the editor's edge; the value's button still has the whole value in its name. `trailblazor.css`, `TreeViewTests.ItemEnd_ShouldCutAValueShortAndKeepEditingOnScreen_WhenAnInPlaceEditorIsInARowOnAPhone`, `TbInPlaceEditorTests.Render_ShouldShowTheValueInAButtonNamedForEditingIt_WhenCalled`
- [x] The save button refuses a draft a field rejects, as Enter does, and shows busy and ignores more presses while the app's save runs. `TbInPlaceEditorTests.SaveAsync_ShouldKeepTheEditorOpen_WhenARequiredFieldIsEmpty`, `TbInPlaceEditorTests.SaveAsync_ShouldIgnoreAnotherSaveOrCancel_WhenOnSaveIsStillRunning`
- [x] A save the app fails keeps the editor open with the draft and shows an error. `TbInPlaceEditorTests.OnSave_ShouldKeepTheDraftAndShowTheError_WhenItReturnsFalse`, `TbInPlaceEditorTests.OnSave_ShouldKeepTheDraftAndShowTheError_WhenItThrows`
- [x] With `SaveOnBlur`, clicking out of the editor saves it, with the same checks, and leaves focus where it went; moving between the field and the editor's buttons doesn't save. `InPlaceEditorTests.InPlaceEditor_ShouldSaveAndLeaveFocusAlone_WhenFocusLeavesAnEditorThatSavesOnBlur`, `TbInPlaceEditorTests.SaveOnBlur_ShouldSave_WhenFocusLeavesTheEditor`, `TbInPlaceEditorTests.SaveOnBlur_ShouldKeepTheEditorOpenWithoutMovingFocus_WhenARequiredFieldIsEmpty`
- [x] With `SaveOnBlur`, switching to another browser tab or app doesn't save, unless a dock panel has a browser window of its own. `InPlaceEditorTests.InPlaceEditor_ShouldStayOpen_WhenTheUserOnlySwitchesWindows`, `DockManagerPopOutTests.Edit_ShouldSave_WhenTheUserSwitchesWindowsWhileAPanelHasOneOfItsOwn`
- [x] With `SaveOnBlur`, pressing Save or Cancel keeps focus in the field, so a browser that doesn't focus a pressed button, as Safari and Firefox on macOS don't, doesn't save before Cancel. `InPlaceEditorTests.InPlaceEditor_ShouldKeepTheValue_WhenCancelIsPressedWhereButtonsTakeNoFocus`
- [x] The fields are read only while the app's save runs. `TbInPlaceEditorTests.OnSave_ShouldMakeTheFieldsReadOnlyUntilItAnswers_WhenRunning`

## Touch

- [x] Tapping does what clicking does, and nothing needs hover. `TbInPlaceEditor.razor`

## Focus

- [x] The value is a button named "Edit", the label and the value it shows, in the app's `Display` when it gives one, or the placeholder while it's empty. `TbInPlaceEditorTests.Render_ShouldShowTheValueInAButtonNamedForEditingIt_WhenCalled`, `TbInPlaceEditorTests.Display_ShouldShowTheValueItsWayAndNameTheButtonByIt_WhenGiven`
- [x] An editor opened from code takes focus, even from a menu that gives focus back to its button as it closes, and saving or canceling moves focus to the value. `InPlaceEditorTests.InPlaceEditor_ShouldTakeFocusThenGiveItToTheValue_WhenRenamedFromAMenu`, `InPlaceEditorTests.InPlaceEditor_ShouldStartOpenWithFocus_WhenItsItemIsAdded`
- [x] An editor closed from code moves focus to the value only if focus was in the editor. `InPlaceEditorTests.InPlaceEditor_ShouldMoveOnlyTheFocusItHeld_WhenTheAppClosesIt`
- [x] The editor is a group named by the label, with buttons named Save and Cancel. `TbInPlaceEditorTests.EditAsync_ShouldShowTheEditorWithTheDraft_WhenPressed`
- [x] `tb-visually-hidden` in `Classes.Label` hides the label from sight; it still names the value's button and the editor, and the helpers in both packages find the editor by it. `TbInPlaceEditorTests.Classes_ShouldHideTheLabelFromSightAndKeepItAsTheName_WhenTheLabelIsVisuallyHidden`, `InPlaceEditorTests.InPlaceEditor_ShouldStayNamedAndFoundByItsLabel_WhenTheLabelIsHiddenFromSight`
- [x] In forced colors, the value keeps a border, so it reads as editable. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`
- [x] A refused save moves focus to the first field with an error, whose message the screen reader reads with it, as a form's submit does. `TbInPlaceEditorTests.SaveAsync_ShouldKeepTheEditorOpen_WhenARequiredFieldIsEmpty`
- [x] A failed save's error is announced, and describes the editor's group. `TbInPlaceEditorTests.OnSave_ShouldKeepTheDraftAndShowTheError_WhenItReturnsFalse`

## Testing helpers

- [x] The editor counts each edit, save and cancel in `data-commits` once the app's `OnSave`, `ValueChanged` and `EditingChanged` have finished, and Playwright's `EditAsync`, `SaveAsync` and `CancelAsync` wait for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAnEditorBuilderTourLightboxOrMentionIsSlow`

## Telemetry

- [x] With a `TelemetryName`, saving or canceling with a key says its input is `keyboard`. `InputTelemetryTests.InPlaceEditor_ShouldCountAsTheKeyboard_WhenAKeySavesOrCancels`
