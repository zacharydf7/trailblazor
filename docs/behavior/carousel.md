# Carousel

Pattern: [Carousel](https://www.w3.org/WAI/ARIA/apg/patterns/carousel/), with buttons for each slide

Familiar apps: the featured stories at the top of a news site, a store's home page banners, a photo gallery's slides

## Keyboard

- [x] Tab reaches the stop button first, when there is one, then previous, next, the shown slide's content and each slide's button. `CarouselTests.Carousel_ShouldStopItsSlidesAtTheStopButton_WhenTabbedInto`, `CarouselTests.Carousel_ShouldTabThroughItsControlsInOrder_WhenTabbedInto`
- [x] Enter or Space on next shows the next slide, and focus stays on the button. `CarouselTests.Carousel_ShouldShowTheNextSlideAndReadItOut_WhenNextIsPressedFromTheKeyboard`
- [x] Keyboard focus anywhere in the carousel stops slides that turn by themselves until the start button is pressed, even after a click put focus there first. `CarouselTests.Carousel_ShouldStopItsSlidesAtTheStopButton_WhenTabbedInto`, `CarouselTests.Carousel_ShouldStopItsSlides_WhenTabMovesFocusOnFromAClickedButton`, `TbCarouselTests.AutoPlayInterval_ShouldStayStoppedUntilStartIsPressed_WhenKeyboardFocusEntersAndLeaves`
- [x] At the end of a carousel that doesn't loop, next turns off but keeps focus. `CarouselTests.Carousel_ShouldKeepFocusOnNext_WhenTheKeysReachTheLastSlideOfOneThatDoesntLoop`

## Pointer

- [x] Previous and next move between slides and wrap around the ends, or stop there without `Loop`. `TbCarouselTests.Buttons_ShouldMoveBetweenSlidesAndWrapAround_WhenPressed`, `TbCarouselTests.Render_ShouldTurnOffTheButtonsAtTheEnds_WhenItDoesntLoop`
- [x] A slide's button shows that slide and is marked as the current one. `TbCarouselTests.Picker_ShouldShowTheSlideItNamesAndMarkIt_WhenItsButtonIsPressed`
- [x] Turning slides pause while the pointer is over the carousel or focus from a click is in it, and go on once the pointer and focus have both left. A timer tick that was already on its way doesn't turn them after a pause begins, the interval changes or the carousel leaves the page. `CarouselTests.Carousel_ShouldPauseItsTurningSlides_WhenThePointerIsOverIt`, `CarouselTests.Carousel_ShouldKeepItsSlidesTurning_WhenAClickFocusesAButtonAndThePointerLeaves`, `TbCarouselTests.AutoPlayInterval_ShouldPauseAndGoOn_WhenThePointerOrAPointersFocusComesAndGoes`, `TbCarouselTests.AutoPlayInterval_ShouldStayOnTheSlide_WhenATickQueuedBeforeAPauseRunsAfterIt`, `TbCarouselTests.AutoPlayInterval_ShouldWaitTheNewInterval_WhenATickOfTheOldOneRunsAfterTheChange`, `TbCarouselTests.Carousel_ShouldNotTurn_WhenATickQueuedBeforeItIsDisposedRunsAfterIt`
- [x] A turn moves the slides: the arriving one comes in from the end of the line for next and from the start for previous, mirrored in right-to-left text, wrapping keeps the button's direction, and pressing a slide's button moves forward or back toward that slide. `CarouselMoveTests.Carousel_ShouldBringTheSlideInFromTheWayItTurns_WhenItWrapsEitherWayInEitherDirection`, `TbCarouselTests.Transition_ShouldMoveInTheButtonsDirection_WhenItWrapsAround`, `TbCarouselTests.Transition_ShouldMoveTowardThePickedSlide_WhenAPickIsPressed`
- [x] A turn during a move replaces it, with never more than two slides drawn, and the earlier move's end changes nothing. `CarouselMoveTests.Carousel_ShouldReplaceTheMoveWithTwoSlidesDrawn_WhenTurnedAgainWhileMoving`, `TbCarouselTests.Transition_ShouldReplaceTheMoveAndIgnoreItsEnd_WhenTheSlidesTurnAgainDuringIt`
- [x] Slides that turn by themselves move on each turn and count their interval from the end of the move. `CarouselMoveTests.Carousel_ShouldMoveEachTurnAndSettle_WhenItsSlidesTurnByThemselves`, `TbCarouselTests.AutoPlayInterval_ShouldCountItsIntervalFromTheMovesEnd_WhenATurnMovesTheSlides`
- [x] In right-to-left text, the previous and next chevrons mirror, so next points toward the end of the line and previous toward the start. `TbCarouselTests.Render_ShouldMirrorThePreviousAndNextChevronsInRightToLeftText_WhenCalled`
- [x] In forced-colors mode, the shown slide's button takes the system's highlight. `CarouselTests.Carousel_ShouldMarkTheShownSlidesButtonInTheSystemHighlight_WhenColorsAreForced`
- [x] The stop button stops the turning slides until it's pressed again. `TbCarouselTests.AutoPlayInterval_ShouldTurnTheSlidesAndStopWhenAsked_WhenGivenAnInterval`
- [x] With `SlidesPerView`, that many slides show side by side in equal columns, and the picker has a button for each place the first shown slide can take. `CarouselMoveTests.Carousel_ShouldLayItsSlidesSideBySideInEqualColumns_WhenSeveralShowAtOnce`, `TbCarouselTests.SlidesPerView_ShouldShowThatManySlidesWithAPickForEachPlace_WhenGiven`
- [x] With several slides shown, previous and next move by one slide and wrap after the last place, or stop there without `Loop`; with no more slides than that, all show, with no picker, and the buttons turn nothing. `TbCarouselTests.SlidesPerView_ShouldMoveByOneSlideAndWrapAfterTheLastPlace_WhenNextIsPressed`, `TbCarouselTests.SlidesPerView_ShouldTurnOffNextAtTheLastPlace_WhenItDoesntLoop`, `TbCarouselTests.SlidesPerView_ShouldShowEverySlideWithoutAPickerOrTurns_WhenThereAreNoMoreSlidesThanThat`
- [x] With several slides shown, a turn slides the row by the slides leaving view, toward the start of the line for next and the end for previous, mirrored in right-to-left text, even with a fade; a wrap slides back along the row. `CarouselMoveTests.Carousel_ShouldShiftTheRowTheWayItTurns_WhenSeveralShowInEitherDirection`, `TbCarouselTests.SlidesPerView_ShouldSlideTheRowByTheSlidesLeavingView_WhenItTurns`, `TbCarouselTests.SlidesPerView_ShouldSlideAlongTheRow_WhenItWrapsAround`
- [x] `PreviousContent`, `NextContent` and `PickTemplate` replace the chevrons and dots, and the buttons keep their names and turns. `TbCarouselTests.PreviousContentAndNextContent_ShouldReplaceTheChevronsAndKeepTheButtonsWorking_WhenGiven`, `TbCarouselTests.PickTemplate_ShouldDrawEachPickAndKeepItsName_WhenGiven`
- [x] A `PickTemplate` button is at least 24 pixels across and is ringed while its slide shows, with the system's highlight in forced-colors mode. `CarouselTests.PickTemplate_ShouldRingTheShownSlidesButtonAndKeepEachEasyToPress_WhenGiven`
- [x] A mouse drag on the slides doesn't turn them. `CarouselSwipeTests.Carousel_ShouldLeaveTheSlideAndTheScrollToThePage_WhenAFingerDragsUpOrAMouseDragsSideways`

## Touch

- [x] Tapping the buttons does what clicking does. `TouchTests.Carousel_ShouldTurn_WhenItsButtonsAreTapped`
- [x] A finger swiping toward the start of the line shows the next slide, and toward the end the previous one, mirrored in right-to-left text. `CarouselSwipeTests.Carousel_ShouldTurnTheWayTheFingerSwipes_WhenSwipedSideways`, `CarouselSwipeTests.Carousel_ShouldTurnTheOtherWay_WhenSwipedInRightToLeftText`
- [x] An up or down drag, or a short one, turns nothing and leaves the page to scroll. `CarouselSwipeTests.Carousel_ShouldLeaveTheSlideAndTheScrollToThePage_WhenAFingerDragsUpOrAMouseDragsSideways`
- [x] A swipe turns the slides at once for someone who asks for reduced motion. `CarouselSwipeTests.Carousel_ShouldTurnWithoutAMove_WhenSwipedWithReducedMotion`
- [x] `Swipeable="false"` turns swiping off and leaves sideways drags to the page. `CarouselSwipeTests.Carousel_ShouldIgnoreSwipes_WhenSwipeableIsOff`, `TbCarouselTests.Swipeable_ShouldLeaveTheMarkAndTheScriptOut_WhenTurnedOff`, `TbCarouselTests.Swipeable_ShouldMarkTheCarouselAndLoadItsScript_WhenLeftOn`
- [ ] A real swipe on a phone turns the slides, and a real up or down drag scrolls the page. UNCONFIRMED #332

## Focus

- [x] Screen readers hear a carousel named by its label, and each slide as a slide named "2 of 3", or by its own label. `TbCarouselTests.Render_ShouldBeANamedCarouselShowingItsFirstSlide_WhenCalled`
- [x] A slide the user brings in is read out; slides that turn by themselves aren't. `TbCarouselTests.AutoPlayInterval_ShouldTurnTheSlidesAndStopWhenAsked_WhenGivenAnInterval`
- [x] Removing an earlier slide keeps the shown one shown and reports its new position. `TbCarouselTests.Remove_ShouldKeepTheShownSlideAndReportItsNewIndex_WhenAnEarlierSlideGoes`
- [x] A slide added later takes its place in the markup, and the shown one stays shown and reports its new position. If it comes before the browser has shown the first slides, the carousel starts at its first place as usual. `CarouselTests.Carousel_ShouldPutASlideInItsPlace_WhenItComesLaterThanTheOnesAfterIt`, `TbCarouselTests.Slide_ShouldTakeItsPlaceInThePage_WhenItIsAddedBeforeTheOthers`, `TbCarouselTests.Slide_ShouldTakeItsPlaceInThePage_WhenItsDataIsReadyDuringTheFirstRender`, `MarkupOrderTests.Add_ShouldNotKnowTheOrder_WhenAnItemComesAfterTheMarkupsEnd`, `MarkupOrderTests.Add_ShouldNotKnowTheOrder_WhenTheMarkupHoldsNoItemItself`
- [x] A slide inside a component of the app's own turns with the others and takes its place in the markup. `TbCarouselTests.Next_ShouldHideTheSlideBefore_WhenThatSlideIsInAnotherComponent`, `TbCarouselTests.ActiveIndex_ShouldBeAPlaceInThePage_WhenTheFirstSlideIsInAnotherComponent`
- [x] An `ActiveIndex` set in the same render that adds or removes slides counts the slides as they are after the change, and the slide that was showing stays until the page has said where a new one sits. `TbCarouselTests.ActiveIndex_ShouldWaitForTheOrderWhileTheShownSlideStays_WhenItIsSetWhileThePageIsAsked`, `TbCarouselTests.ActiveIndex_ShouldShowANewSlide_WhenItIsAddedInTheSameRender`, `TbCarouselTests.ActiveIndex_ShouldBeTheLastOneGiven_WhenItChangesBeforeTheSlidesCome`, `TbCarouselTests.ActiveIndex_ShouldBeThePlaceAmongTheSlidesLeft_WhenAnEarlierOneIsRemovedInTheSameRender`
- [x] During a move, the slide moving out stays drawn but is hidden from assistive technology and inert, and axe finds nothing during or after the move. `TbCarouselTests.Transition_ShouldKeepTheLeavingSlideDrawnButOutOfReach_WhenTheSlidesTurnUntilTheMoveEnds`, `CarouselMoveTests.Carousel_ShouldHaveNoAccessibilityViolations_WhenMovingAndOnceSettled`
- [x] For someone who asks for reduced motion, or with `CarouselTransition.None`, a turn is instant. `CarouselMoveTests.Carousel_ShouldTurnWithoutAMove_WhenTheUserAsksForReducedMotion`, `TbCarouselTests.Transition_ShouldTurnAtOnce_WhenItIsNoneOrMotionIsReduced`
- [x] Slides don't turn by themselves for someone who asks for reduced motion. `CarouselTests.Carousel_ShouldStartWithItsSlidesStill_WhenTheUserAsksForReducedMotion`, `TbCarouselTests.AutoPlayInterval_ShouldStartStopped_WhenTheUserAsksForReducedMotion`
- [x] With the app's `Carousels.AutoPlay` off, as `UseTestDefaults()` sets it, slides start stopped and turn once the start button is pressed. `TbCarouselTests.AutoPlayInterval_ShouldStartStoppedAndTurnOnceStarted_WhenTheAppTurnsAutoPlayOff`
- [x] The slide buttons are a group named "Choose slide to display". `TbCarouselTests.Render_ShouldGroupThePickerUnderAName_WhenItShows`

## Telemetry

- [x] With a `TelemetryName`, a swipe says its input is `pointer`. `InputTelemetryTests.Swipe_ShouldCountAsAPointer_WhenItTurnsACarouselOrALightbox`

## Not applicable

- Arrow keys between slides: this follows the pattern's basic carousel, where each button is its own tab stop. Arrow keys belong to the tabbed carousel, whose slide picker is a tab list.
