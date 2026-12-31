# Product tour

Pattern: [Dialog (modal)](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/), one for each step

Familiar apps: the first-run walkthroughs in Figma and Notion, GitHub's tours of new features

## Keyboard

- [x] Each new step gets focus, and Tab stays in it. `TourTests.Tour_ShouldKeepFocusInTheStep_WhenTabbing`
- [x] Escape skips the tour, and focus goes back to the button that started it. `TourTests.Tour_ShouldGiveFocusBack_WhenEscapeSkipsIt`
- [x] Next, Back, Done and Skip tour move through the steps or end the tour. `TbTourTests.NextAsync_ShouldMoveThroughTheStepsAndShowEach_WhenPressed`, `TbTourTests.NextAsync_ShouldEndTheTourAsCompleted_WhenPressedOnTheLastStep`, `TbTourTests.SkipAsync_ShouldEndTheTourAsSkipped_WhenPressed`

## Pointer

- [x] Each step sits beside its target, which the shade rings while dimming the rest of the page. `TourTests.Tour_ShouldPlaceTheStepByItsTargetAndRingIt_WhenShown`
- [x] The page around the step can't be clicked while the tour shows. `TourTests.Tour_ShouldPlaceTheStepByItsTargetAndRingIt_WhenShown`
- [x] A step whose target isn't on the page, or whose selector isn't valid, shows in the middle of the window. `TourTests.Tour_ShouldCenterTheStep_WhenItsTargetIsMissingOrNotValid`
- [x] For someone who asks for reduced motion, the highlight moves to each target at once. `TourTests.Tour_ShouldMoveTheHighlightAtOnce_WhenReducedMotionIsPreferred`

## Touch

- [x] Tapping the buttons does what clicking does, and nothing needs hover. `TbTour.razor`

## Focus

- [x] Each step is a modal dialog named by its title and described by its body and its position, such as "2 of 5", or by its position alone when it has no body. `TbTourTests.Render_ShouldShowTheStepAsADialogNamedByItsTitle_WhenOpen`, `TbTourTests.NextAsync_ShouldMoveThroughTheStepsAndShowEach_WhenPressed`
- [x] The page behind the tour is inert until it ends, so screen readers and Tab can't reach it. `TourTests.Tour_ShouldMakeThePageBehindItInert_WhenShown`
- [x] The app hears whether the tour was completed or skipped. `TbTourTests.NextAsync_ShouldEndTheTourAsCompleted_WhenPressedOnTheLastStep`, `TbTourTests.Escape_ShouldEndTheTourAsSkipped_WhenTheScriptHearsIt`
- [x] In forced colors, the tour's step has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, it counts `trailblazor.control.shown` as it first shows, `go_forward` and `go_back` for each press of Next and Back, and `complete` or `skip` as it ends. Skipping with Escape says its input is `keyboard`. `TbTourTests.TelemetryName_ShouldCountTheTourShownEachStepAndHowItEnded_WhenGiven`, `InputTelemetryTests.Tour_ShouldCountAsTheKeyboard_WhenEscapeSkipsIt`

## Testing helpers

- [x] The tour counts each step and end in a hidden `span` with `data-tour-commits` once the app's `ActiveIndexChanged`, `OpenChanged` and `OnFinished` have finished. The span stays while the tour is closed, and Playwright's `NextAsync`, `BackAsync` and `SkipAsync` wait for it. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAnEditorBuilderTourLightboxOrMentionIsSlow`
