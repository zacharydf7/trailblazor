# File upload

Pattern: none in the Authoring Practices; it's the browser's own file input

Familiar apps: a native file input, the drop zones in GitHub and Google Drive

## Keyboard

- [x] Tab reaches the file input, and Enter or Space opens the browser's picker, since it's the native input. `FileUploadTests.Input_ShouldOpenTheBrowsersPicker_WhenTabbedToAndAKeyIsPressed`
- [x] The zone shows a focus ring while the input has keyboard focus. `trailblazor.css`
- [x] Each listed file's remove button and the clear button are reachable and named. `FileUploadTests.Upload_ShouldHaveNoAccessibilityViolations_WhenFilesAreListed`

## Pointer

- [x] Clicking anywhere on the zone opens the picker, since the input covers it. `trailblazor.css`
- [x] Clicking the label opens the picker, since it points at the input. `TbFileUpload.razor`
- [x] The zone highlights while a file is dragged over it, and stops when it leaves. `FileUploadTests.Zone_ShouldShowItIsReady_WhenAFileIsDraggedOverIt`
- [x] Dropping a file chooses it, and one of another type is left out with a reason. `FileUploadTests.Choose_ShouldLeaveOutAndExplainOtherTypes_WhenDroppedFilesDontMatchAccept`
- [x] Dropping a file on a disabled or read-only zone does nothing, rather than the browser opening the file. `FileUploadTests.Zone_ShouldRefuseADrop_WhenTheFieldIsDisabled`, `FileUploadTests.Zone_ShouldRefuseADrop_WhenTheFieldIsReadOnly`, `FileUploadTests.Zone_ShouldRefuseADrop_WhenADisabledFieldIsOnAStaticPage`, `FileUploadTests.Zone_ShouldRefuseADrop_WhenTheDragTargetsTheTextOfItsPrompt`, `FileUploadTests.Zone_ShouldShowNoDropAndGetNoDrop_WhenAFileIsDraggedOverADisabledField`
- [x] With `DropTarget`, a file dropped anywhere on that area goes to the field, and the area shows an outline while a file is over it. Of fields that share an area, the first enabled one that shows takes the file, and a field behind a modal dialog takes none. A blank `DropTarget` or one that isn't a selector names no area. `FileUploadTests.DropTarget_ShouldMarkTheAreaAndGiveTheFieldTheFile_WhenOneIsDroppedBesideTheZone`, `FileUploadTests.DropTarget_ShouldRefuseTheFile_WhenAModalDialogCoversTheField`, `FileUploadTests.DropTarget_ShouldPostTheFile_WhenThePageIsStatic`, `TbFileUploadTests.Render_ShouldNameNoDropArea_WhenDropTargetIsBlankOrAFolderIsChosen`
- [x] On a page with a drop zone, a `DropTarget` or a chat that takes attachments, a file dropped where nothing takes it, or on the area of a disabled field, does nothing. Dragged text, a drop target of the app's own and an editor that only handles the drop are left alone. `FileUploadTests.Page_ShouldRefuseAFile_WhenDroppedWhereNothingTakesIt`, `ChatTests.Drop_ShouldBeRefusedAndUnmarkTheChat_WhenTheFileIsDraggedOffIt`, `FileUploadTests.Page_ShouldLeaveTheAppsOwnTargetsAlone_WhenAFileIsDraggedOverThem`
- [ ] In Firefox and Safari, a real file dropped on a disabled or read-only zone, or where nothing takes it, leaves the page where it is, and one dropped on a `DropTarget` area reaches the field. UNCONFIRMED
- [x] Canceling the picker keeps the listed files, since only a change event updates them. `TbFileUpload.cs`
- [x] Without `Append`, choosing again replaces the files. `TbFileUploadTests.Choose_ShouldReplaceTheEarlierFiles_WhenFilesAreChosenAgain`
- [x] With `Multiple` and `Append`, choosing or dropping again adds to the files, skips one already listed with a message, and counts every file toward `MaxFiles`; a field that takes one file still replaces it. `TbFileUploadTests.Append_ShouldAddTheNewFilesAndSkipOnesAlreadyListed_WhenFilesAreChosenAgain`, `TbFileUploadTests.Append_ShouldRefuseFilesPastMaxFilesCountingTheListedOnes_WhenFilesAreChosenAgain`, `TbFileUploadTests.Append_ShouldStillReplaceTheFile_WhenTheFieldTakesOnlyOne`, `TbFileUploadTests.Choose_ShouldKeepTwoFilesThatLookTheSame_WhenTheFieldDoesntAppend`
- [x] With `RejectAllWhenTooMany`, a choice or drop that would go past `MaxFiles` adds none of its files and says how many are allowed, a choice that fits is taken whole, a field that takes one refuses two files the same way, and with `Append` the listed files count toward the limit and stay. `TbFileUploadTests.Choose_ShouldTakeNoneAndSaySo_WhenRejectAllWhenTooManyIsSetAndThereAreMoreThanMaxFiles`, `TbFileUploadTests.Choose_ShouldTakeNone_WhenRejectAllWhenTooManyIsSetAndTwoFilesGoToAFieldThatTakesOne`, `FileUploadTests.ChooseAsync_ShouldReturnWithTheListKept_WhenAnAppendingFieldRefusesTheWholeChoice`, `TbFileUploadTests.Choose_ShouldTakeEveryFile_WhenRejectAllWhenTooManyIsSetAndTheChoiceFits`, `TbFileUploadTests.Append_ShouldKeepTheListAndAddNone_WhenRejectAllWhenTooManyIsSetAndAChoiceGoesPastMaxFiles`
- [x] `Labels.TooMany` and `Labels.TooManyOne` can say how many files there would be, in `{1}`, counting the listed ones but not those left out for another reason. `TbFileUploadTests.Labels_ShouldSayHowManyFilesThereWouldBe_WhenThereAreTooMany`
- [x] With `Multiple` and `Append`, the input's `data-ready` waits until the script that keeps the earlier files is attached. `TbFileUploadTests.Ready_ShouldWaitForTheScriptToKeepEarlierFiles_WhenItAppends`
- [x] With `Folder`, the picker chooses a folder and the field takes every file in it and in the folders inside it, each readable and named by its path, starting with the folder's name; the input's `data-ready` waits until the script that names the files is attached, and asks again when `Folder` or `Append` changes while either is on. `FileUploadTests.Folder_ShouldTakeEveryFileNamedByItsPath_WhenAFolderIsChosen`, `TbFileUploadTests.Folder_ShouldPickAFolderAndTakeEveryFile_WhenSet`, `TbFileUploadTests.Ready_ShouldWaitForTheScriptToNameFilesByTheirPaths_WhenItTakesAFolder`, `TbFileUploadTests.Ready_ShouldAskTheScriptAgain_WhenFolderIsTurnedOnLater`, `TbFileUploadTests.Render_ShouldSayAFolderIsChosen_WhenItTakesAFolder`
- [x] Dropping a folder on a `Folder` field takes its files with their paths. `FileUploadTests.Folder_ShouldTakeEveryFileNamedByItsPath_WhenAFolderIsDropped`
- [ ] A static form posts a `Folder` field's files without their paths. UNCONFIRMED
- [x] With `Append`, the earlier files stay readable after a later choice, as soon as `ValueChanged` runs, on the server and in WebAssembly. `FileUploadTests.Append_ShouldKeepTheEarlierFilesReadable_WhenMoreAreChosen`
- [x] Clearing lets the same file be chosen again. `FileUploadTests.Clear_ShouldLetTheSameFileBeChosenAgain_WhenAFileWasCleared`
- [x] Dropping a file again after removing it takes it back. `FileUploadTests.Drop_ShouldTakeTheFileAgain_WhenItWasRemoved`, `FileUploadTests.Remove_ShouldEmptyTheInputAndKeepTheOtherFilesReadable_WhenOneOfSeveralIsRemoved`
- [x] An app that takes each file and empties the field, with `Value="[]"` or by setting its value to null, gets the same file again when it's dropped again, and can still read the file it was given. `FileUploadTests.Drop_ShouldTakeTheSameFileAgainAndStayReadable_WhenTheAppTakesItAndEmptiesTheField`, `TbFileUploadTests.Value_ShouldEmptyTheBrowsersInput_WhenTheAppEmptiesItAfterAChoice`
- [x] A file that was left out, such as one that was too large, can be dropped again. `TbFileUploadTests.Choose_ShouldEmptyTheBrowsersInput_WhenEveryFileIsLeftOut`
- [x] The prompt's icon is level with its text and set apart from it, including when `ZoneContent` holds an icon and text of the app's own. `FileUploadTests.Prompt_ShouldKeepItsIconLevelWithItsTextAndApartFromIt_WhenItIsTheFieldsOrTheApps`
- [x] `Size` sets the height of the zone, or makes the button as tall as other controls of that size, and `MaxListHeight` lets a long list scroll. `FileUploadTests.Size_ShouldSetTheHeightOfTheZoneAndTheButton_WhenGiven`, `TbFileUploadTests.Render_ShouldMarkItsSize_WhenGivenASize`, `TbFileUploadTests.MaxListHeight_ShouldLetTheListScroll_WhenGiven`, `trailblazor.css`
- [x] Without `DropZone` it's a button that takes one file. `FileUploadTests.Button_ShouldTakeOneFile_WhenThereIsNoDropZone`
- [x] A click handler can open the picker from code. `FileUploadTests.Open_ShouldOpenThePickerFromCodeAndLetItBeCleared_WhenButtonsAsk`
- [x] A disabled or read-only zone shows no ready highlight while a file is dragged over it. `FileUploadTests.Zone_ShouldNotLookReady_WhenAFileIsDraggedOverADisabledOrReadOnlyField`

## Saved files

- [x] `SavedFiles` are listed before the chosen files, marked as uploaded, each with its size and a link that opens in a new tab if given. A static page lists them too. Without `OnSavedFileRemove` they have no remove button. `TbFileUploadSavedFilesTests.Render_ShouldListTheSavedFilesFirst_WhenGiven`, `TbFileUpload.razor`
- [x] Removing a saved file asks the app, which can refuse by leaving it listed. Its `Error` is shown and read out until files are next chosen or cleared or a saved one is removed. `TbFileUploadSavedFilesTests.Remove_ShouldTakeTheFileOffOrLeaveIt_WhenTheAppDeletesItOrRefuses`
- [x] Saved files count toward `MaxFiles` and are never sent by `Upload`. In a field that takes one file, a chosen file shows in place of the saved one. `TbFileUploadSavedFilesTests.Choose_ShouldCountTheSavedFilesTowardMaxFiles_WhenMoreAreChosen`, `TbFileUploadSavedFilesTests.Choose_ShouldShowInPlaceOfTheSavedFile_WhenTheFieldTakesOne`
- [x] A saved file is enough for `Required`, and for a model's `[Required]` when its property starts as an empty list. Removing the last one asks for a file and reads that out. Choosing a file and removing it again leaves an unchanged form unchanged. `TbFileUploadSavedFilesTests.Required_ShouldPassUntilTheLastSavedFileIsRemoved_WhenNoFileIsChosen`
- [x] The clear button and `ClearAsync` take off only the chosen files. `TbFileUploadSavedFilesTests.Clear_ShouldKeepTheSavedFiles_WhenFilesAreChosen`

## Touch

- [x] A tap on the native input opens the device's own picker, which honors `accept`. `TbFileUpload.razor`

## Focus

- [x] Removing a file moves focus to the input, since its button goes with it. `FileUploadTests.Remove_ShouldDropTheFileAndFocusTheInput_WhenClicked`
- [x] Removing a saved file keeps focus on its button until the app has answered, then moves it to the input, unless focus has moved to another control. If the app refuses, focus stays on the button. `FileUploadTests.RemoveSaved_ShouldMoveFocusOnlyWithTheFile_WhenTheAppTakesAWhile`, `FileUploadTests.RemoveSaved_ShouldFocusTheInput_WhenThePressFocusesAnElementAroundTheField`
- [x] The clear button moves focus to the input. `TbFileUpload.cs`
- [x] With `AutoUpload="false"`, the Upload button keeps focus when pressing it leaves nothing to send, though it is then turned off. `FileUploadTests.UploadButton_ShouldKeepFocus_WhenPressingItLeavesNothingToSend`
- [x] A disabled or read-only field turns off the picker and every button. `TbFileUploadTests.Render_ShouldTurnOffThePickerAndEveryButton_WhenReadOnly`, `TbFileUploadSendTests.Cancel_ShouldBeOff_WhenTheFieldIsReadOnly`
- [x] With `MaxListHeight`, the list is a stop for Tab, named as the field is, while the field is disabled or read-only and the files' buttons are off, or while it lists only saved files without buttons. `TbFileUploadTests.MaxListHeight_ShouldMakeTheListAStop_WhenTheFieldIsReadOnly`, `TbFileUploadSavedFilesTests.Render_ShouldListTheSavedFilesFirst_WhenGiven`
- [x] `Hidden` keeps the field out of sight and out of the tab order. `TbFileUploadTests.Render_ShouldKeepTheFieldOutOfSightAndReachButShowWhyFilesWereLeftOut_WhenHidden`
- [x] A `Hidden` field takes no room, so it doesn't make a short dialog scroll. `HeldInTests.Dialog_ShouldNotScroll_WhenItHoldsAHiddenFileUpload`
- [x] A file's cancel button becomes its retry button when the upload stops, and the reverse, so focus stays on it. `FileUploadTests.CancelAndRetry_ShouldKeepTheFocusOnTheFilesButton_WhenPressed`
- [x] Screen readers hear when each file is sent or fails, and nothing when one is canceled or as its progress moves. `TbFileUploadSendTests.Upload_ShouldShowProgressThenUploaded_WhenTheUploadSucceeds`, `TbFileUploadSendTests.Retry_ShouldSendTheFileAgain_WhenItsUploadFailed`, `TbFileUploadSendTests.Cancel_ShouldStopTheUploadAndOfferRetry_WhenPressed`
- [x] In forced colors, the drop zone keeps its dashed border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`
- [x] The input's name is the field's label and then the words shown in the zone or on the button, such as "Photos Choose files", so voice control finds it by either. Without a label it's those words, and an `aria-labelledby` of the app's replaces both. `TbFileUploadTests.Name_ShouldHoldTheWordsShownInTheField_WhenItHasALabelOrNot`, `TbFileUploadTests.Name_ShouldBeTheApps_WhenItGivesAriaLabelledBy`

## Uploading

- [x] With `Upload`, each file shows its progress and a cancel button while it is sent, then "Uploaded", or "Couldn't upload" or "Canceled" with a retry button. `TbFileUploadSendTests.Upload_ShouldShowProgressThenUploaded_WhenTheUploadSucceeds`, `TbFileUploadSendTests.Retry_ShouldSendTheFileAgain_WhenItsUploadFailed`, `TbFileUploadSendTests.Cancel_ShouldStopTheUploadAndOfferRetry_WhenPressed`
- [x] At most `MaxConcurrent` files are sent at once, three unless set, and the others wait their turn; with `AutoUpload` off they wait for the Upload button. `TbFileUploadSendTests.Upload_ShouldSendAtMostMaxConcurrentAtOnce_WhenMoreFilesAreChosen`, `TbFileUploadSendTests.Upload_ShouldWaitForTheUploadButton_WhenAutoUploadIsOff`
- [x] Clearing the field or resetting its form stops every upload, and removing a waiting file keeps it from being sent. `TbFileUploadSendTests.Clear_ShouldStopTheUploads_WhenTheFieldIsEmptied`, `TbFileUploadSendTests.Reset_ShouldStopTheUploadsAndEndTheWait_WhenTheFormResets`, `TbFileUploadSendTests.Remove_ShouldKeepAWaitingFileFromBeingSent_WhenPressed`
- [x] A failed `Upload` is logged as a warning with its exception, with event ID 47000 (`CallFailed`), and counted in `trailblazor.control.failed` with the action `upload` when the field has a `TelemetryName`, and the count carries `error.type`. `LoadFailureTests.FileUpload_ShouldLogAWarningAndCountTheFailure_WhenItsUploadThrows`
- [x] With a `TelemetryName`, each `Upload` call runs in a `TbFileUpload upload` span and records how long it took in `trailblazor.load.duration`, with the action `upload`. `LoadDurationTests.FileUpload_ShouldTraceAndTimeEachUpload_WhenNamed`
- [x] A real file's stream reaches `Upload` on the server and in WebAssembly. `FileUploadTests.Upload_ShouldSendTheFileThroughItsStream_WhenChosenOnTheServerOrInWebAssembly`
- [x] `FileTemplate` shows a file in place of its name and size, and the testing helpers still find it by name. `TbFileUploadSendTests.FileTemplate_ShouldShowInPlaceOfTheNameAndSize_WhenGiven`
- [x] With `Append`, uploaded and failed files stay listed with their status when more are chosen. `TbFileUploadSendTests.Append_ShouldKeepTheUploadedAndFailedFiles_WhenMoreAreChosen`
- [x] `InputElement` is the field's file input, which holds the chosen files in the browser, so the PDF viewer can open one without an upload. `TbFileUploadTests.InputElement_ShouldBeSet_WhenTheFieldHasRendered`, `TbPdfViewerEndToEndTests.BrowserFile_ShouldOpenAnyFileAnUploadLists_WhenItWasChosenWithoutUploading`

## Telemetry

- [x] With a `TelemetryName`, each press of a file's Cancel counts `cancel`, and each press of its Retry counts `retry`. `TbFileUploadSendTests.CancelAndRetry_ShouldEachBeCounted_WhenTheFieldHasATelemetryName`
- [x] With a `TelemetryName`, choosing files, removing one and the clear button each count one `change`; a saved file the app refuses to remove counts nothing, and neither does `ClearAsync` from the app's code. `FieldTelemetryTests.FileUpload_ShouldCountTheClearButtonButNotClearAsync_WhenTheFieldIsEmptied`, `FieldTelemetryTests.FileUpload_ShouldCountRemovingAFile_WhenTheUserRemovesOne`, `FieldTelemetryTests.FileUpload_ShouldCountRemovingASavedFile_WhenTheAppTakesItOff`

## Not applicable

- Pasting a file: a native file input takes none.
