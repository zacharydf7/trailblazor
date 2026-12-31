# Slider

Pattern: [Slider](https://www.w3.org/WAI/ARIA/apg/patterns/slider/), [Multi-thumb slider](https://www.w3.org/WAI/ARIA/apg/patterns/slider-multithumb/)

Familiar apps: the volume slider in an OS or video player, the price range filter on shopping sites

## Keyboard

- [x] Right raises the value by `Step`. `SliderTests.Slider_ShouldStepJumpAndReachTheEnds_WhenTheKeysAreUsed`
- [x] Up raises the value, and Left and Down lower it, since each thumb is a native range input. `TbSlider.razor`
- [x] Page Up and Page Down move by a larger amount, which the browser picks. `TbSlider.razor`
- [x] Home and End go to `Min` and `Max`. `SliderTests.Slider_ShouldStepJumpAndReachTheEnds_WhenTheKeysAreUsed`
- [x] `OnValueCommitted` is raised once a key has moved the thumb. `SliderTests.Slider_ShouldStepJumpAndReachTheEnds_WhenTheKeysAreUsed`
- [x] On a range slider, Tab moves between the thumbs, and each stops at the other. `SliderTests.RangeSlider_ShouldMoveEachThumbAndStopItAtTheOther_WhenUsedWithTheKeys`
- [x] On a multi slider, Tab moves from thumb to thumb, and a key that pushes one past the next stops it there, even when the field's value doesn't change. With `AllowCrossing` it passes, and its value keeps its place in the list. `MultiSliderTests.MultiSlider_ShouldStopAThumbAtTheNextOne_WhenItsKeysPushItPast`, `MultiSliderTests.MultiSlider_ShouldLetAThumbPassTheOthersAndKeepItsPlace_WhenCrossingIsAllowed`, `TbMultiSliderTests.Input_ShouldStopAThumbAtItsNeighbors_WhenCrossingIsOff`
- [x] A read-only slider's keys change nothing, on either kind. `ReadOnlyTests.ReadOnlySlider_ShouldKeepItsValue_WhenDraggedOrMovedWithTheKeys`, `ReadOnlyTests.ReadOnlySwitchAndRangeSlider_ShouldKeepTheirValues_WhenTheUserTriesToChangeThem`
- [x] In right-to-left text, Left raises the value and Right lowers it, in WebKit too. `SliderTests.Slider_ShouldRaiseTheValueWithTheLeftArrow_WhenTheTextIsRightToLeft`, `SliderTests.RangeSlider_ShouldRaiseAThumbWithTheLeftArrow_WhenTheTextIsRightToLeft`
- [x] On a vertical slider or range slider, Up and Right raise the value and Down and Left lower it, in right-to-left text too, and Page Up and Page Down move by the browser's larger amount. `VerticalSliderTests.Sliders_ShouldRaiseTheValueWithUpAndRight_WhenVerticalInEitherTextDirection`

## Pointer

- [x] Clicking the track moves the thumb and fill there. `SliderTests.Slider_ShouldMoveItsThumbAndFillToThePointer_WhenTheTrackIsClicked`
- [x] Dragging updates the value as the thumb moves and commits on release. `SliderExampleTests.SliderExample_ShouldFollowTheThumbAndSaveOnlyOnCommit_WhenItMoves`
- [x] While the thumb moves, the value changes at most every 50 ms and once more when it stops, so a drag over a slow link doesn't send a message per frame. The commit has the value where the drag ended, a range slider's other thumb included. `SliderDragTests.Slider_ShouldReportAFewTimesASecondAndCommitTheLastValue_WhenItMovesEveryFrame`, `SliderDragTests.RangeSlider_ShouldCommitBothThumbsLastValues_WhenOneIsLetGoWhileTheOtherWaits`
- [x] Clicking the label focuses the thumb without changing the value. `TbSliderTests.Render_ShouldBeARangeInputNamedByItsLabel_WhenCalled`, `TbSliderBase.razor`
- [x] Each thumb of a range slider can be dragged. `SliderDragTests.RangeSlider_ShouldLetEachThumbBeDragged_WhenTheyShareATrack`
- [x] A thumb dragged past the other stops at it. `TbSliderTests.Input_ShouldStopAThumbAtTheOther_WhenItIsDraggedPastIt`
- [x] With both thumbs on one value, dragging down moves the start thumb and dragging up the end thumb, at the ends of the track too. A press that doesn't move changes nothing. `SliderDragTests.RangeSlider_ShouldPartItsThumbsTheWayThePointerGoes_WhenTheyShareAValue`, `SliderDragTests.RangeSlider_ShouldChangeNothing_WhenAPressOnSharedThumbsDoesntMove`
- [x] Clicking a range slider's track moves the nearer thumb there and focuses it, in right-to-left text too. Holding the press and moving the pointer drags that thumb. `SliderDragTests.RangeSlider_ShouldMoveTheNearerThumbToThePointer_WhenTheTrackIsClicked`, `SliderDragTests.RangeSlider_ShouldFollowThePointer_WhenATrackPressIsHeldAndDragged`, `SliderDragTests.RangeSlider_ShouldMoveTheNearerThumb_WhenTheTrackIsClickedInRightToLeftText`
- [x] Clicking the track away from thumbs on one value moves the one on that side. `SliderDragTests.RangeSlider_ShouldMoveTheThumbOnThatSide_WhenTheTrackIsClickedAwayFromSharedThumbs`
- [x] A drag from thumbs on one value can change direction while they still share it, so a wobble doesn't lock in the wrong thumb. `SliderDragTests.RangeSlider_ShouldLetADragChangeDirection_WhileItsThumbsShareAValue`
- [x] A drag from thumbs on different values that overlap on screen moves the one on the side it heads to, rather than stopping at the other, and a wobble to the other side puts back the thumb it picked. `SliderDragTests.RangeSlider_ShouldMoveTheThumbOnTheSideThePointerHeadsTo_WhenItsThumbsOverlap`, `SliderDragTests.RangeSlider_ShouldReturnTheThumbAWobblePicked_WhenADragFromOverlappingThumbsTurnsBack`
- [x] A thumb dragged into the other and back keeps moving. `SliderDragTests.RangeSlider_ShouldKeepDraggingAThumb_WhenItMeetsTheOtherAndComesBack`
- [x] A press on a read-only or disabled range slider's track changes nothing. `SliderDragTests.RangeSlider_ShouldChangeNothing_WhenItsTrackIsPressedWhileReadOnlyOrDisabled`
- [x] Clicking a multi slider's track moves the nearest thumb there and focuses it, and a drag from thumbs on one value moves the one on the side it heads to. A thumb the app adds can be dragged. `MultiSliderTests.MultiSlider_ShouldMoveTheNearestThumbToThePointer_WhenTheTrackIsClicked`, `MultiSliderTests.MultiSlider_ShouldPartThumbsTheWayThePointerGoes_WhenTheyShareAValue`, `MultiSliderTests.MultiSlider_ShouldDrawAThumbThatMoves_WhenTheAppAddsAValue`
- [x] Dragging a read-only slider changes nothing, on either kind. `ReadOnlyTests.ReadOnlySlider_ShouldKeepItsValue_WhenDraggedOrMovedWithTheKeys`, `ReadOnlyTests.ReadOnlyRangeSlider_ShouldKeepItsThumb_WhenDragged`
- [x] A vertical slider's thumb drags up and down, with the value rising upward in right-to-left text too, and commits on release. `VerticalSliderDragTests.Slider_ShouldFollowTheThumbUpAndCommit_WhenItsVerticalThumbIsDragged`
- [x] On a vertical range slider, a press on the track moves the nearer thumb, and neither a track press dragged past the other thumb nor a thumb dragged past it lets the thumbs cross. `VerticalSliderDragTests.RangeSlider_ShouldMoveTheNearerThumbAndStopItAtTheOther_WhenAVerticalTrackIsPressedAndDragged`, `VerticalSliderDragTests.RangeSlider_ShouldStopAThumbAtTheOther_WhenItsVerticalThumbIsDraggedPastIt`
- [x] On a vertical multi slider, a press on the track moves the nearest thumb, and Up raises a thumb's value. `MultiSliderTests.MultiSlider_ShouldMoveTheNearestThumbAndRaiseOneWithUp_WhenVertical`
- [x] A mark's label lines up with its tick in step with where it sits, so the first starts at its tick and the last ends at it, and on a narrow page neither reaches past the slider. `SliderTests.Marks_ShouldKeepTheirLabelsInTheSliderAndTicksOnTheirValues_WhenThePageIsNarrow`
- [x] A vertical slider's mark labels and shown value stay inside the slider, even when it is only as wide as its content. `VerticalSliderTests.Slider_ShouldKeepItsMarkLabelsAndValueInside_WhenVerticalAndAsWideAsItsContent`
- [x] A vertical slider's mark labels are centered on their ticks, the end ones too, at every size. `VerticalSliderTests.Slider_ShouldCenterEachMarkLabelOnItsValue_WhenVertical`
- [x] The shown value, and the one screen readers hear, are written in the user's culture, such as "2,5" in German, on a range or multi slider too, unless `ValueFormatter` words them. `TbSliderTests.Value_ShouldBeShownAndSpokenInTheUsersCulture_WhenGivenNoFormatter`
- [x] A `double` shows as it is written: 0.15 reads 0.15, on .NET 11 too, where converting it to a `decimal` gives 0.1499999999999999944. `TbSliderTests.Render_ShouldShowTheValueAsItIsWritten_WhenBoundToADouble`
- [x] A medium slider's label and helper text are the size of a text field's; a small one's are smaller and a large one's larger. `FieldSizeTests.HelperText_ShouldMatchATextFields_WhenTheFieldHasARootOfItsOwn`, `FieldSizeTests.Slider_ShouldSizeItsHelperTextAsItsLabel_WhenSmallOrLargeWithInfo`

## Touch

- [x] Touch on a thumb is the browser's own, since each thumb is a native range input, unless a press lands on both of a range slider's thumbs. `TbSlider.razor`, `range-slider.js`
- [x] Each `Size` scales the thumb and track, and the slider stays 24px high at every size, so it's easy to press. `SizeTests.Slider_ShouldScaleTheTrackButKeepA24PixelTarget_WhenSmallMediumOrLarge`
- [x] The thumb is centered on the track at every size, on a vertical slider too. `SizeTests.Slider_ShouldCenterItsThumbOnTheTrack_WhenSmallMediumOrLarge`
- [x] On a range slider, a tap on the track moves the nearer thumb, and a finger sliding across drags it. A finger sliding from thumbs on one value separates them, and so does one sliding from thumbs that overlap, in Chromium. `SliderDragTests.RangeSlider_ShouldMoveTheNearerThumb_WhenTheTrackIsTapped`, `SliderDragTests.RangeSlider_ShouldFollowAFinger_WhenItSlidesAcrossTheTrack`, `SliderDragTests.RangeSlider_ShouldSeparateItsThumbs_WhenAFingerSlidesFromThem`, `SliderDragTests.RangeSlider_ShouldMoveTheThumbOnTheSideAFingerHeadsTo_WhenItsThumbsOverlap`
- [x] A finger scrolling the page from a range slider's track changes nothing and takes no focus, in Chromium. From thumbs that overlap, the page doesn't scroll, since their own touch handling is held back, but the swipe still changes nothing and takes no focus. `SliderDragTests.RangeSlider_ShouldStayPut_WhenAFingerStartsScrollingOnTheTrack`, `SliderDragTests.RangeSlider_ShouldStayPut_WhenAFingerStartsScrollingOnOverlappingThumbs`
- [x] On a vertical range slider, a finger sliding up or down the track drags the nearer thumb, in Chromium. `VerticalSliderDragTests.RangeSlider_ShouldFollowAFinger_WhenItSlidesUpAVerticalTrack`
- [x] A finger sliding sideways from a vertical range slider's track scrolls the page and changes nothing, in Chromium. `VerticalSliderDragTests.RangeSlider_ShouldStayPutAndLetThePageScroll_WhenAFingerSlidesSidewaysFromAVerticalTrack`
- [x] A finger dragging a single vertical slider's thumb up or down moves it rather than scrolling the page, in Chromium. `VerticalSliderDragTests.Slider_ShouldFollowAFingerWithoutScrollingThePage_WhenItsVerticalThumbIsDragged`
- [ ] A finger scrolling the page from a range slider's track changes nothing on phones, which relies on the browser canceling the press. UNCONFIRMED
- [ ] Two fingers on one range slider can each drag a thumb. UNCONFIRMED
- [ ] A finger sliding from thumbs that overlap separates them on phones, which relies on the browser letting the page hold back a thumb's own touch handling. UNCONFIRMED
- [ ] Tapping a single slider's track moves the thumb there on phones. UNCONFIRMED
- [ ] A range slider's thumbs can be dragged on phones, though they're just 18px across, or 15px when small. UNCONFIRMED

## Focus

- [x] The track stands out from the surface at 3:1 or more in every palette and theme (WCAG 1.4.11), and the thumbs, filled with the surface, stand out from the track. `TokensTests.SliderTrack_ShouldReachThreeToOneOnTheSurface_WhenAPaletteAndThemeAreApplied`
- [x] The thumb shows a focus ring for keyboard focus, and forced colors keep it. `SliderTests.Slider_ShouldRingItsThumb_WhenFocusedWithColorsForced`
- [x] Forced colors keep a vertical slider's track and fill in system colors, and the fill rises from the bottom in right-to-left text too. `VerticalSliderTests.Slider_ShouldFillUpFromTheBottomInSystemColors_WhenVerticalWithColorsForced`
- [x] A click on a range slider's track focuses the thumb without the ring, and the ring appears once a key is pressed, or when focus comes back. `SliderDragTests.RangeSlider_ShouldHoldBackTheRingUntilAKey_WhenTheTrackIsClicked`, `SliderDragTests.RangeSlider_ShouldStopHoldingBackTheRing_WhenFocusLeavesTheThumb`
- [x] A read-only slider stays focusable. `ReadOnlyTests.ReadOnlySlider_ShouldKeepItsValue_WhenDraggedOrMovedWithTheKeys`
- [x] A disabled slider can't take focus. `SliderExampleTests.StatesExample_ShouldMarkOneReadOnlySoItPostsAndDisableTheOther_WhenRendered`
- [x] A slider whose `Min` equals its `Max` shows that value, disabled, and isn't required of the user. `TbSliderTests.Render_ShouldShowTheOneValueDisabled_WhenMinEqualsMax`, `TbSliderTests.Validate_ShouldNotAskForTheOneValue_WhenARequiredSlidersMinEqualsMax`
- [x] `FocusAsync` moves focus to the thumb, to a range slider's start thumb, or to a multi slider's first thumb; a multi slider with no values does nothing. `FieldFocusTests.FocusAsync_ShouldMoveFocusToTheFieldsInput_WhenCalled`, `TbMultiSliderTests.FocusAsync_ShouldDoNothing_WhenTheSliderHasNoValues`
- [x] Moving between a range slider's thumbs doesn't raise `OnFocus` or `OnBlur`. `TbFieldBase.cs`
- [x] A range slider's thumbs are named by the label followed by "Minimum" or "Maximum", which `Labels` replaces. `TbSliderTests.Render_ShouldNameEachThumbByTheLabelAndItsEnd_WhenARangeSlider`, `TbSliderTests.Labels_ShouldNameTheThumbs_WhenGiven`
- [x] A multi slider's thumbs are named by the label followed by "Value 1", "Value 2" and so on, which `ThumbLabel` replaces. `TbMultiSliderTests.Render_ShouldDrawAThumbForEachValueNamedByTheLabelAndItsPlace_WhenCalled`, `TbMultiSliderTests.ThumbLabel_ShouldNameEachThumb_WhenGiven`
- [x] A vertical slider's thumbs have `aria-orientation="vertical"`. `TbSliderTests.Render_ShouldMarkEveryThumbVertical_WhenVertical`
- [x] An `id` given to a range slider stays on its root, and its thumbs get it with `-start` and `-end` after it. `TbSliderTests.RangeSlider_ShouldNameItsThumbsFromTheFieldsId_WhenGivenAnId`

## Telemetry

- [x] With a `TelemetryName`, a drag counts one `change` when the thumb is let go, not one for each value it passes, and each arrow key counts one, since its keys raise the thumb's input and change events together. `FieldTelemetryTests.Slider_ShouldCountADragOnceWhenLetGo_WhenItMovesThroughSeveralValues`, `slider-keys.js`

## Mistakes

- [x] A `Min`, `Max` or `Step` that doesn't fit throws, with the slider's label or id and all three values. `TbSliderTests.Render_ShouldThrow_WhenTheLimitsOrStepDontFitTheType`

## Not applicable

- The mouse wheel: the pattern doesn't ask for it, and it would catch page scrolling.
- Clicking a mark or its label: marks are decoration, hidden from screen readers.
