# Segmented control

Pattern: [Radio group](https://www.w3.org/WAI/ARIA/apg/patterns/radio/), a `TbRadioGroup` with `Segmented`

Familiar apps: the unit switch (°C or °F) in a weather app's settings, and the size choice on a shop's product page

## Keyboard

- [x] The control is one tab stop, landing on the chosen segment, since its segments are native radios that share a name. `TbRadioGroupTests.Render_ShouldBeALabeledRadioGroupWhoseRadiosShareAName_WhenCalled`, `SegmentedControlTests.SegmentedControl_ShouldRingTheFocusedSegment_WhenItHasKeyboardFocus`
- [x] The arrow keys choose the next or previous segment, and focus moves with them. `SegmentedControlTests.SegmentedControl_ShouldMoveTheChoice_WhenAnArrowKeyIsPressed`
- [x] In a read-only control, the arrow keys move focus without choosing a segment, on a static page too. `ReadOnlyTests.ReadOnlyRadioGroup_ShouldKeepItsChoice_WhenTheUserTriesAnother`
- [x] The focused segment shows a focus ring around it, since its radio is hidden. `SegmentedControlTests.SegmentedControl_ShouldRingTheFocusedSegment_WhenItHasKeyboardFocus`
- [x] Arrows wrap at the ends of the control in Chromium and Firefox. `SegmentedControlTests.SegmentedControl_ShouldWrapAround_WhenAnArrowKeyIsPressedAtTheEnd`
- [ ] In Safari, arrows wrap at the ends of the control too. #1257
- [x] In right-to-left text, Left moves to the next segment and Right to the previous one in Chromium and Firefox. WebKit's radios keep Left as the previous one (#1257). `SegmentedControlTests.SegmentedControl_ShouldMoveWithLeftToTheNextSegment_WhenTheTextIsRightToLeft`

## Pointer

- [x] Clicking anywhere on a segment chooses it. `SegmentedControlTests.SegmentedControl_ShouldChooseASegment_WhenItIsClicked`
- [x] The chosen segment is filled and its radio's circle is hidden. `SegmentedControlTests.SegmentedControl_ShouldFillTheChosenSegmentAndHideTheRadios_WhenRendered`
- [x] Pointing at a segment shades it, unless it is chosen or can't be chosen. `SegmentedControlTests.SegmentedControl_ShouldShadeOnlySegmentsItCanChoose_WhenHovered`
- [x] A click on a read-only control's segment changes nothing. `ReadOnlyTests.ReadOnlyRadioGroup_ShouldKeepItsChoice_WhenTheUserTriesAnother`
- [x] In forced-colors mode, the chosen segment takes the system's highlight. `SegmentedControlTests.SegmentedControl_ShouldHighlightTheChosenSegment_WhenColorsAreForced`
- [x] A segment's hover shade fades in over the fast motion token, and a newly chosen segment's text changes color while the fill slides to it; both change at once with reduced motion. `MotionTests.ItemFill_ShouldFadeIn_WhenHovered`, `MotionTests.Segment_ShouldFadeItsText_WhenChosen`, `ReducedMotionTests.Example_ShouldHaveNoMotion_WhenMotionIsReduced`
- [x] When another segment is chosen, the fill slides to it over `--tb-motion-duration-normal`, straight from the old segment to the new one, also to a segment on another row, in Chrome, Edge and Safari 26 or later; Firefox can't animate anchored edges, so the fill moves at once there. With reduced motion the fill moves at once. `MotionTests.SegmentFill_ShouldSlideFromTheOldSegmentToTheNew_WhenAnotherIsChosen`, `MotionTests.SegmentFill_ShouldSlideToTheNextRow_WhenTheSegmentsWrap`, `MotionTests.SegmentFill_ShouldMoveAtOnce_WhenMotionIsReduced`
- [x] The sliding fill is a copy the group draws: the old segment drops its own fill at once, and the new one takes it when the copy lands. `MotionTests.Segment_ShouldTakeItsOwnFillOnlyWhenTheSlideLands_WhenChosen`
- [x] Where the fill slides, a segment's hover shade goes at once when the pointer leaves, as a segment's fill does when another is chosen. `MotionTests.Segment_ShouldDropItsHoverShadeAtOnce_WhenThePointerLeaves`
- [x] At rest the chosen segment's text sits on the segment's own fill, so axe measures its contrast rather than listing it for review. `AxeTests.SegmentText_ShouldPassTheContrastCheck_WhenAxeMeasuresIt`
- [x] A disabled control, or a disabled chosen segment, draws no copy under the chosen segment, so the fill dims with the segment. `SegmentedControlTests.SegmentedControl_ShouldDrawNoSlidingFill_WhenTheGroupIsDisabled`, `SegmentedControlTests.SegmentedControl_ShouldDrawNoSlidingFill_WhenOnlyTheChosenSegmentIsDisabled`

## Touch

- [x] Tapping a segment does what clicking does, since its radio covers the whole segment. `trailblazor.css`

## Focus

- [x] Screen readers hear a group named by its label, and each segment as a radio named by its text. `RadioGroupTests.RadioGroup_ShouldBeNamedByItsLegend_WhenLabelIsSet`
- [x] A read-only control's segments stay focusable. `TbRadioGroupTests.Render_ShouldKeepEveryRadioFocusable_WhenReadOnly`
- [x] A static form posts the chosen segment's value. `RadioGroupTests.RadioGroup_ShouldPostItsValue_WhenChosenInAStaticForm`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- Choosing several segments at once: use a toggle group, whose items each stay pressed.
