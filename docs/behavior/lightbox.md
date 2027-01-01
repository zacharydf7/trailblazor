# Lightbox

Pattern: [Dialog (modal)](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/)

Familiar apps: photo viewers in Google Photos, GitHub's image previews, online shops' product photos

## Keyboard

- [x] Left and Right show the previous and next image, swapped in right-to-left text, and a new `ActiveIndex` from the app shows that image fitted. `TbLightboxTests.Render_ShouldShowTheParentsIndexFitted_WhenItChangesWhileOpen`, `LightboxTests.Lightbox_ShouldMoveBetweenImagesWithTheArrowKeys_WhenFocusIsInIt`
- [x] The image and zoom the user chose stay when the app renders again with the `ActiveIndex` it gave before. Opening the lightbox again starts on `ActiveIndex`. `TbLightboxTests.Render_ShouldKeepTheUsersImageAndZoom_WhenTheParentRendersWithTheIndexItGaveBefore`, `TbLightboxTests.Render_ShouldKeepTheZoom_WhenTheParentGivesBackTheIndexTheUserMovedTo`, `TbLightboxTests.Render_ShouldStartOnTheParentsImage_WhenOpenedAgainWithTheSameIndex`
- [x] On a zoomed image, the arrow keys scroll it instead. `LightboxTests.Lightbox_ShouldPanAZoomedImage_WhenItsStageHasFocus`
- [x] + and - zoom a step, 0 fits the image again, R and Shift+R turn it. `LightboxTests.Lightbox_ShouldZoomAndTurnWithKeys_WhenFocusIsInIt`
- [x] Escape closes the lightbox, and focus goes back to the thumbnail that opened it. `LightboxTests.Lightbox_ShouldGiveFocusBack_WhenClosedWithEscape`
- [x] Tab never reaches the page behind the lightbox, which is a modal dialog. `DialogTests.Dialog_ShouldFocusTheFirstFieldAndKeepFocusOffThePage_WhenModal`

## Pointer

- [x] A double click zooms to twice the fitted size and back. `TbLightboxTests.DoubleClick_ShouldZoomToTwiceTheFittedSizeAndBack_WhenOnTheStage`
- [x] Dragging a zoomed image pans it. `LightboxTests.Lightbox_ShouldPanAZoomedImage_WhenDraggedWithTheMouse`
- [x] A finger that touches a zoomed image while the mouse is dragging it doesn't move it or end the drag. `SecondFingerTests.Lightbox_ShouldGoOnPanning_WhenAFingerTapsTheZoomedImageDuringAMouseDrag`
- [x] Each image fits the window at its own shape, never past its own size, including after a quarter turn. `LightboxTests.Lightbox_ShouldFitTheImageToTheWindow_WhenShownOrTurned`

## Touch

- [x] A swipe moves to the previous or next image while the image isn't zoomed, one image per swipe, even after a touch the browser took over for a scroll or pinch. `LightboxTests.Lightbox_ShouldMoveBetweenImages_WhenSwiped`, `LightboxTests.Lightbox_ShouldMoveOneImage_WhenSwipedAfterACanceledTouch`

## Screen readers

- [x] Each new image is read out with its alt text and position, as focus stays on the button. `TbLightboxTests.NextAsync_ShouldShowTheNextImageAndWrapAround_WhenPressed`, `LightboxTests.Lightbox_ShouldMoveBetweenImagesWithTheArrowKeys_WhenFocusIsInIt`
- [x] An image slower than the app's `Busy.ShowDelay` shows a spinner and is read out as loading; a quicker one shows nothing extra. `TbLightboxTests.Image_ShouldShowAndSayThatItIsLoading_WhenItTakesLongerThanTheBusyDelay`, `TbLightboxTests.Image_ShouldShowNoSpinner_WhenItLoadsQuickly`, `LightboxTests.Image_ShouldShowASpinnerThenItselfAndAMessageForOneThatIsMissing_WhenTheNetworkIsSlow`
- [x] An image that fails to load gives way to a message and its alt text until another image shows or the lightbox opens again, and the message is read out. `TbLightboxTests.Image_ShouldSayItIsMissingUntilAnotherShows_WhenItFailsToLoad`, `TbLightboxTests.Image_ShouldStartAfresh_WhenTheLightboxOpensAgain`, `LightboxTests.Image_ShouldShowASpinnerThenItselfAndAMessageForOneThatIsMissing_WhenTheNetworkIsSlow`
- [x] A zoomed image's scrolling area is a `group` in the tab order, with no name of its own, so the alt text is read once, by the image. `TbLightboxTests.ZoomInAsync_ShouldStepUpToFourTimesAndMakeTheStageATabStop_WhenPressed`
- [x] Zooming back out while the image's area has focus keeps focus there, so the keys go on working. `LightboxTests.Lightbox_ShouldKeepFocusOnTheStage_WhenItsImageIsZoomedBackOut`
- [x] In forced colors, the lightbox has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`

## Testing helpers

- [x] Playwright's `NextAsync` and `PreviousAsync` return once the app's `ActiveIndexChanged` has finished, which the buttons count in `data-clicks`. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAnEditorBuilderTourLightboxOrMentionIsSlow`

## Telemetry

- [x] With a `TelemetryName`, a swipe says its input is `pointer`, and an arrow key `keyboard`. `InputTelemetryTests.Swipe_ShouldCountAsAPointer_WhenItTurnsACarouselOrALightbox`
- [x] With a `TelemetryName`, its previous, next, zoom, rotate and fit buttons, and a double click's zoom, count `show_previous`, `show_next`, `zoom`, `rotate` and `fit`. `TbLightboxTests.TelemetryName_ShouldCountEachButtonPressed_WhenGiven`, `TbLightboxTests.TelemetryName_ShouldCountADoubleClicksZoom_WhenGiven`
- [x] With a `TelemetryName`, an image that fails to load counts as a failed `load`. `TbLightboxTests.Image_ShouldSayItIsMissingUntilAnotherShows_WhenItFailsToLoad`

## Not applicable

- Pinching to zoom the image: the zoom buttons, keys and a double click zoom it, and a pinch zooms the page as it does anywhere.
