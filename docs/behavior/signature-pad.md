# Signature pad

Pattern: none in the APG; a group holding a drawing area, which is an image with a label, and buttons, with a typed name as the way to sign without a pointer

Familiar apps: the signature box of a parcel delivery app, and of an e-signing service

## Keyboard

- [x] Tab reaches Undo, Clear and Type your name, and Type your name is a toggle that switches the pad to a field for the name. `SignaturePadTests.TypeName_ShouldSignFromTheKeyboard_WhenTheToggleIsPressed`, `TbSignaturePadTests.TypeNameAsync_ShouldSignWithTheTypedName_WhenTheNameIsTyped`
- [x] Switching between drawing and typing starts the signature over. `TbSignaturePadTests.TypeName_ShouldStartTheSignatureOver_WhenTheToggleSwitchesBackToDrawing`
- [x] The full-screen dialog opens on Undo, or on Done when nothing is drawn, since Undo is off then. `SignaturePadTests.FullScreen_ShouldOpenOnAButtonThatWorks_WhenSomethingIsDrawnAndWhenNothingIs`
- [x] Escape closes the full-screen dialog, keeping what's drawn, and focus goes back to Full screen. `SignaturePadTests.FullScreen_ShouldDrawInADialogAsBigAsTheWindow_WhenPressed`

## Pointer

- [x] Pressing on the pad and moving draws a stroke, kept in the pad's own space, whatever size it's shown at. `SignaturePadTests.Draw_ShouldKeepPointsInTheSignaturesSpace_WhenThePadIsShownSmaller`, `SignaturePadTests.Draw_ShouldAddAStrokeAndUndoTakesItBack_WhenDrawnWithTheMouse`, `TbSignaturePadTests.DrawAsync_ShouldAddTheStrokeToTheValue_WhenAStrokeIsDrawn`
- [x] A stroke that runs off the pad stays inside it. `TbSignaturePadTests.DrawAsync_ShouldKeepThePointsInsideThePad_WhenAStrokeRunsOffIt`
- [x] Undo takes back the last stroke, and Clear empties the pad. `TbSignaturePadTests.UndoAsync_ShouldTakeBackTheLastStroke_WhenThereAreSeveral`, `TbSignaturePadTests.ClearAsync_ShouldEmptyThePad_WhenSomethingIsDrawn`
- [x] `StrokeColor`, `StrokeWidth` and `Background` set the pad's pen and background, including the stroke still being drawn. `SignaturePadTests.Draw_ShouldUseThePadsPen_WhenGivenAColorAndWidth`, `TbSignaturePadTests.Render_ShouldDrawThePadInThePensColorWidthAndBackground_WhenGivenThem`
- [x] A disabled or read-only pad can't be drawn on or changed. `TbSignaturePadTests.DrawAsync_ShouldChangeNothing_WhenThePadIsDisabledOrReadOnly`
- [x] `SpaceHeight` sets how high the signature's space is beside its width of 600, which gives the pad its shape, and the pointer draws in that space. `SignaturePadTests.Draw_ShouldMapThePointerIntoTheHigherSpace_WhenGivenASpaceHeight`, `TbSignaturePadTests.Render_ShouldGiveThePadTheSpacesShape_WhenGivenASpaceHeight`, `TbSignaturePadTests.DrawAsync_ShouldKeepTheStrokeInThePadsSpace_WhenGivenASpaceHeight`, `TbSignaturePadTests.Render_ShouldThrow_WhenGivenASpaceHeightThatIsntPositive`
- [x] A signature the pad is given shows, and takes new strokes, in its own space, whatever the pad's `SpaceHeight`, and a typed name takes the pad's. `TbSignaturePadTests.DrawAsync_ShouldKeepAStoredSignatureInItsOwnSpace_WhenThePadsSpaceDiffers`, `TbSignaturePadTests.UndoAsync_ShouldKeepTheSignaturesSpace_WhenAStrokeIsLeft`, `TbSignaturePadTests.TypeNameAsync_ShouldKeepThePadsSpace_WhenGivenASpaceHeight`
- [x] `ShowFullScreen` adds a Full screen button that opens a dialog as big as the window, which draws on the same signature in the same shape, larger, and Done closes it. `SignaturePadTests.FullScreen_ShouldDrawInADialogAsBigAsTheWindow_WhenPressed`, `TbSignaturePadTests.FullScreen_ShouldOpenADialogThatDrawsOnTheSameSignature_WhenPressed`, `TbSignaturePadTests.FullScreen_ShouldAttachTheScriptToTheDialogsSurface_WhenEachDialogOpens`, `TbSignaturePadTests.Render_ShouldShowNoFullScreenButton_WhenShowFullScreenIsOff`
- [x] Opening the full-screen dialog again while the last one fades out gives the new one a working drawing area, and turning `ShowFullScreen` off closes the dialog for good. `TbSignaturePadTests.FullScreen_ShouldAttachTheScriptToTheNewDialog_WhenOpenedAgainWhileTheLastOneFadesOut`, `TbSignaturePadTests.FullScreen_ShouldCloseAndStayClosed_WhenShowFullScreenIsTurnedOffAndOnAgain`
- [x] Full screen is disabled while the pad is disabled or read-only, or a name is typed. `TbSignaturePadTests.FullScreen_ShouldBeDisabled_WhenThePadIsDisabledOrReadOnly`, `TbSignaturePadTests.FullScreen_ShouldBeDisabled_WhenTheNameIsTyped`
- [x] Its label and helper text are the size of a text field's. `FieldSizeTests.HelperText_ShouldMatchATextFields_WhenTheFieldHasARootOfItsOwn`

## Touch

- [x] A press on the pad draws rather than scrolling the page. `trailblazor.css`
- [x] A second finger or a palm that lands during a stroke draws nothing and doesn't end it. `SecondFingerTests.SignaturePad_ShouldDrawOnlyTheFirstFingersStroke_WhenASecondOneLandsDuringIt`
- [x] A pen draws even while a palm that touched the pad first rests on it, and the palm's own mark goes. `SecondFingerTests.SignaturePad_ShouldDrawThePensStroke_WhenAPalmTouchedItFirst`

## Focus

- [x] Undo and Clear keep focus when pressing one leaves nothing drawn, though the button is then turned off. `SignaturePadTests.UndoAndClear_ShouldKeepFocus_WhenPressingThemLeavesNothingDrawn`
- [x] Undo and Clear leave the tab order while the pad is disabled or read-only. `TbSignaturePadTests.UndoAndClear_ShouldLeaveTheTabOrder_WhenThePadIsDisabledOrReadOnly`
- [x] Screen readers hear the pad's label, and whether anything is drawn. `TbSignaturePadTests.Pad_ShouldSayNothingIsDrawn_WhenItStartsEmpty`, `TbSignaturePadTests.DrawAsync_ShouldAddTheStrokeToTheValue_WhenAStrokeIsDrawn`
- [x] In forced colors, the drawing surface keeps its border, and the typed name sits in a field box. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`, `SignaturePadTests.TypedName_ShouldSitInAFieldBox_WhenShown`
- [x] Its page says what it counts with a `TelemetryName`, including each `draw`, `undo`, `clear`, `type`, `draw_instead` and `enter_full_screen`. `ExampleCatalogTests.Example_ShouldDocumentTelemetry_WhenAComponentCountsUses`, `TbSignaturePadTests.FullScreen_ShouldOpenADialogThatDrawsOnTheSameSignature_WhenPressed`

## Output

- [x] `ToSvg` draws the strokes as round-ended lines, or the typed name as text, and `ToPngAsync` has the browser make a PNG. `TbSignaturePadTests.ToSvg_ShouldDrawEachStrokeAsARoundEndedPath_WhenCalled`, `TbSignaturePadTests.ToSvg_ShouldWriteTheTypedNameAsText_WhenTheNameIsTyped`, `SignaturePadTests.ToPngAsync_ShouldMakeAPng_WhenSigned`
- [x] `ToPngAsync` draws with the pad's pen and background, and `ToSvg` draws with the same three when given them, the background under the strokes. `TbSignaturePadTests.ToPngAsync_ShouldDrawWithThePadsPen_WhenCalled`, `TbSignaturePadTests.ToSvg_ShouldDrawInThePensWidthOverTheBackground_WhenGivenThem`
- [x] `ToSvg` and `ToPngAsync` draw the signature's whole space, as high as its `SpaceHeight`. `TbSignaturePadTests.ToSvg_ShouldDrawTheWholeSpace_WhenTheSpaceIsHigher`, `TbSignaturePadTests.ToPngAsync_ShouldMakeAnImageTheSizeOfTheSignaturesSpace_WhenTheSpaceIsHigher`
- [x] A PNG larger than one Blazor Server message, 32 KB by default, reaches the app, because `ToPngAsync` streams it from the browser. `SignaturePadTests.ToPngAsync_ShouldReachTheServer_WhenThePngIsLargerThanAMessage`
- [x] A signature stored without a space, such as one saved before `SpaceHeight`, reads as 200 high and draws as it did. `TbSignaturePadTests.ToSvg_ShouldDrawAsBefore_WhenTheSignatureWasStoredWithoutASpace`, `TbSignaturePadTests.Equals_ShouldCompareStrokesPointByPoint_WhenCalled`
- [x] A signature's `SpaceHeight` must be positive, whether set in code or read from JSON. `TbSignaturePadTests.SpaceHeight_ShouldThrow_WhenASignatureIsGivenOneThatIsntPositive`

## Telemetry

- [x] With a `TelemetryName`, strokes, undo, clear and switching count their own actions in place of `change`, and a typed name counts `change` when its box is left. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, `FieldTelemetryTests.SignaturePad_ShouldCountATypedNameAsAChange_WhenItsBoxIsLeft`
