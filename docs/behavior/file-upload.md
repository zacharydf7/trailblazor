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
- [ ] In Firefox and Safari, a real file dropped on a disabled or read-only zone leaves the page where it is. UNCONFIRMED
- [x] Canceling the picker keeps the listed files, since only a change event updates them. `TbFileUpload.cs`
- [x] Without `Append`, choosing again replaces the files. `TbFileUploadTests.Choose_ShouldReplaceTheEarlierFiles_WhenFilesAreChosenAgain`
- [x] With `Multiple` and `Append`, choosing or dropping again adds to the files, skips one already listed with a message, and counts every file toward `MaxFiles`; a field that takes one file still replaces it. `TbFileUploadTests.Append_ShouldAddTheNewFilesAndSkipOnesAlreadyListed_WhenFilesAreChosenAgain`, `TbFileUploadTests.Append_ShouldRefuseFilesPastMaxFilesCountingTheListedOnes_WhenFilesAreChosenAgain`, `TbFileUploadTests.Append_ShouldStillReplaceTheFile_WhenTheFieldTakesOnlyOne`, `TbFileUploadTests.Choose_ShouldKeepTwoFilesThatLookTheSame_WhenTheFieldDoesntAppend`
- [x] With `RejectAllWhenTooMany`, a choice or drop that would go past `MaxFiles` adds none of its files and says how many are allowed, a choice that fits is taken whole, a field that takes one refuses two files the same way, and with `Append` the listed files count toward the limit and stay. `TbFileUploadTests.Choose_ShouldTakeNoneAndSaySo_WhenRejectAllWhenTooManyIsSetAndThereAreMoreThanMaxFiles`, `TbFileUploadTests.Choose_ShouldTakeNone_WhenRejectAllWhenTooManyIsSetAndTwoFilesGoToAFieldThatTakesOne`, `FileUploadTests.ChooseAsync_ShouldReturnWithTheListKept_WhenAnAppendingFieldRefusesTheWholeChoice`, `TbFileUploadTests.Choose_ShouldTakeEveryFile_WhenRejectAllWhenTooManyIsSetAndTheChoiceFits`, `TbFileUploadTests.Append_ShouldKeepTheListAndAddNone_WhenRejectAllWhenTooManyIsSetAndAChoiceGoesPastMaxFiles`
- [x] `Labels.TooMany` and `Labels.TooManyOne` can say how many files there would be, in `{1}`, counting the listed ones but not those left out for another reason. `TbFileUploadTests.Labels_ShouldSayHowManyFilesThereWouldBe_WhenThereAreTooMany`
- [x] With `Multiple` and `Append`, the input's `data-ready` waits until the script that keeps the earlier files is attached. `TbFileUploadTests.Ready_ShouldWaitForTheScriptToKeepEarlierFiles_WhenItAppends`
- [x] With `Folder`, the picker chooses a folder and the field takes every file in it and in the folders inside it, each readable and named by its path, starting with the folder's name; the input's `data-ready` waits until the script that names the files is attached, and asks again when `Folder` or `Append` changes while either is on. `FileUploadTests.Folder_ShouldTakeEveryFileNamedByItsPath_WhenAFolderIsChosen`, `TbFileUploadTests.Folder_ShouldPickAFolderAndTakeEveryFile_WhenSet`, `TbFileUploadTests.Ready_ShouldWaitForTheScriptToNameFilesByTheirPaths_WhenItTakesAFolder`, `TbFileUploadTests.Ready_ShouldAskTheScriptAgain_WhenFolderIsTurnedOnLater`, `TbFileUploadTests.Render_ShouldSayAFolderIsChosen_WhenItTakesAFolder`
- [ ] Dropping a folder on a `Folder` field takes its files with their paths. UNCONFIRMED
- [ ] A static form posts a `Folder` field's files without their paths. UNCONFIRMED
- [x] With `Append`, the earlier files stay readable after a later choice, as soon as `ValueChanged` runs, on the server and in WebAssembly. `FileUploadTests.Append_ShouldKeepTheEarlierFilesReadable_WhenMoreAreChosen`
- [x] Clearing lets the same file be chosen again. `FileUploadTests.Clear_ShouldLetTheSameFileBeChosenAgain_WhenAFileWasCleared`
- [x] Dropping a file again after removing it takes it back. `FileUploadTests.Drop_ShouldTakeTheFileAgain_WhenItWasRemoved`, `FileUploadTests.Remove_ShouldEmptyTheInputAndKeepTheOtherFilesReadable_WhenOneOfSeveralIsRemoved`
- [x] Without `DropZone` it's a button that takes one file. `FileUploadTests.Button_ShouldTakeOneFile_WhenThereIsNoDropZone`
- [x] A click handler can open the picker from code. `FileUploadTests.Open_ShouldOpenThePickerFromCodeAndLetItBeCleared_WhenButtonsAsk`
- [ ] A disabled or read-only zone shows no ready highlight while a file is dragged over it. UNCONFIRMED

## Touch

- [x] A tap on the native input opens the device's own picker, which honors `accept`. `TbFileUpload.razor`

## Focus

- [x] Removing a file moves focus to the input, since its button goes with it. `FileUploadTests.Remove_ShouldDropTheFileAndFocusTheInput_WhenClicked`
- [x] The clear button moves focus to the input. `TbFileUpload.cs`
- [x] A disabled or read-only field turns off the picker and every button. `TbFileUploadTests.Render_ShouldTurnOffThePickerAndEveryButton_WhenReadOnly`, `TbFileUploadSendTests.Cancel_ShouldBeOff_WhenTheFieldIsReadOnly`
- [x] `Hidden` keeps the field out of sight and out of the tab order. `TbFileUploadTests.Render_ShouldKeepTheFieldOutOfSightAndReachButShowWhyFilesWereLeftOut_WhenHidden`
- [x] A `Hidden` field takes no room, so it doesn't make a short dialog scroll. `HeldInTests.Dialog_ShouldNotScroll_WhenItHoldsAHiddenFileUpload`
- [x] A file's cancel button becomes its retry button when the upload stops, and the reverse, so focus stays on it. `FileUploadTests.CancelAndRetry_ShouldKeepTheFocusOnTheFilesButton_WhenPressed`
- [x] Screen readers hear when each file is sent or fails, and nothing when one is canceled or as its progress moves. `TbFileUploadSendTests.Upload_ShouldShowProgressThenUploaded_WhenTheUploadSucceeds`, `TbFileUploadSendTests.Retry_ShouldSendTheFileAgain_WhenItsUploadFailed`, `TbFileUploadSendTests.Cancel_ShouldStopTheUploadAndOfferRetry_WhenPressed`
- [x] In forced colors, the drop zone keeps its dashed border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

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

- [x] With a `TelemetryName`, choosing files, removing one and the clear button each count one `change`; `ClearAsync` from the app's code counts nothing. `FieldTelemetryTests.FileUpload_ShouldCountTheClearButtonButNotClearAsync_WhenTheFieldIsEmptied`, `FieldTelemetryTests.FileUpload_ShouldCountRemovingAFile_WhenTheUserRemovesOne`

## Not applicable

- Pasting a file and dropping outside the zone: the zone is the only drop target, as on a native input.
