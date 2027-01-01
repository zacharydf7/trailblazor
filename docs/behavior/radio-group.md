# Radio group

Pattern: [Radio group](https://www.w3.org/WAI/ARIA/apg/patterns/radio/)

Familiar apps: the browser's own radio buttons, the shipping choice at a checkout, Windows dialog options

## Keyboard

- [x] Tab lands on the chosen radio and is one stop for the group. `RadioGroupTests.RadioGroup_ShouldBeOneTabStopOnTheCheckedOption_WhenTabbedInto`
- [x] With nothing chosen, Tab lands on the first enabled radio, since the radios share a native name. `TbRadio.razor`
- [x] Arrows move to the next or previous option and choose it. `RadioGroupTests.RadioGroup_ShouldMoveTheSelection_WhenAnArrowKeyIsPressed`
- [x] Arrows skip disabled options and wrap at the ends of the group, in WebKit too. `RadioGroupTests.RadioGroup_ShouldWrapPastADisabledOption_WhenAnArrowKeyIsPressedAtTheEnd`
- [x] Space chooses the focused radio when nothing is chosen yet. `TbRadio.razor`
- [x] Fast presses leave the group showing the value the server holds. `CheckboxTests.Controls_ShouldShowTheStateTheServerHolds_WhenEachUpdateIsSlowToComeBack`
- [x] Arrows in a read-only group move focus but choose nothing. `ReadOnlyTests.ReadOnlyRadioGroup_ShouldKeepItsChoice_WhenTheUserTriesAnother`
- [x] In right-to-left text, Left moves to the next option and Right to the previous one, in WebKit too. `RadioGroupTests.RadioGroup_ShouldMoveWithLeftToTheNextOption_WhenTheTextIsRightToLeft`

## Pointer

- [x] With a `Comparer`, such as one matching entities by id, a value loaded again still checks its radio, and checking that radio again leaves the form clean. `ComparerTests.RadioGroup_ShouldCheckTheReloadedValuesOption_WhenGivenAComparer`, `ComparerTests.RadioGroup_ShouldLeaveTheFormClean_WhenTheReloadedValuesOptionIsCheckedAgain`
- [x] A radio whose value is a number of another type, such as `Value="5"` in a group of `decimal`, checks and chooses that number in the group's type. `NumberLiteralOptionsTests.RadioGroup_ShouldChooseByLiteral_WhenItHoldsAnotherNumberType`
- [x] Clicking a radio or its label chooses it. `RadioGroupExampleTests.RadioGroupExample_ShouldShowTheChosenValue_WhenAnOptionIsChosen`
- [x] An option's `Text` is its label when it has no content; when it has both, its content is the label. `TbRadioGroupTests.Render_ShouldLabelAnOptionWithItsText_WhenItHasNoContent`
- [x] All of an option's content, such as a badge, is part of its click target and name. `RadioGroupTests.RadioGroup_ShouldNameAnOptionByAllItsContent_WhenItHoldsABadge`
- [x] A disabled option ignores clicks while the others stay usable. `TbRadioGroupTests.Render_ShouldDisableOneOption_WhenTheOptionIsDisabled`
- [x] A disabled option with a `DisabledReason` shows it under its label, in the plain and segmented looks, and it describes the radio without being part of its name. `TbRadioGroupTests.Render_ShouldDescribeTheOptionByTheReasonAndNameItByItsLabel_WhenDisabledWithAReason`, `RadioGroupTests.Option_ShouldShowItsReasonUnderItsLabel_WhenDisabledWithAReason`
- [x] A disabled group turns off every radio. `TbRadioGroupTests.Render_ShouldDisableTheWholeGroup_WhenDisabledIsSet`
- [x] Clicking another option in a read-only group changes nothing. `ReadOnlyTests.ReadOnlyRadioGroup_ShouldKeepItsChoice_WhenTheUserTriesAnother`
- [x] `LabelPlacement` Start puts the label at the start edge and the option's radio at the end edge, in either reading direction. `CheckboxTests.LabelPlacement_ShouldPutLabelAndControlAtOppositeEdges_WhenGivenStart`

## Touch

- [x] A tap on a radio or its label chooses it, since each is a native radio inside its `<label>`. `TbRadio.razor`

## Focus

- [x] `FocusAsync` moves focus to the chosen radio, or else the first enabled one. `FieldFocusTests.FocusAsync_ShouldMoveFocusToTheFieldsInput_WhenCalled`
- [x] A failed submit moves focus the same way when the group holds the first error. `FormTests.Form_ShouldFocusTheGroupsFirstRadio_WhenASubmitFailsOnARadioGroupFirst`
- [x] `AutoFocus` marks the group, and focus goes to the chosen radio, or else the first one. `FieldFocusAndNameTests.Render_ShouldMarkTheGroupAndNotEachItem_WhenARadioGroupHasAutoFocus`
- [x] A read-only group's radios stay focusable and can't be changed, on a static page too, so a group with nothing chosen can still be reached and read. `TbRadioGroupTests.Render_ShouldKeepEveryRadioFocusable_WhenReadOnly`, `ReadOnlyTests.ReadOnlyRadioGroup_ShouldKeepItsChoice_WhenTheUserTriesAnother`
- [x] Each radio shows a focus ring for keyboard focus. `trailblazor.css`
- [x] A click on another option's label doesn't raise `OnFocus` or `OnBlur`, in a dialog or tab panel too. `GroupFocusEventsTests.RadioGroup_ShouldRaiseNoBlurOrFocus_WhenAnotherOptionsLabelIsClicked`
- [x] The dot is centered in its circle at every size. `FieldSizeTests.RadioDot_ShouldBeWholePixelsFromEachSideOfItsCircle_WhenAnySize`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- Clearing a choice by clicking it again: native radios don't, and the pattern doesn't ask for it. A null option can stand for no choice.
- Home and End: the pattern has no use for them in a radio group.
