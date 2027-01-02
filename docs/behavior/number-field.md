# Number field

Pattern: [Spinbutton](https://www.w3.org/WAI/ARIA/apg/patterns/spinbutton/)

Familiar apps: the browser's number box, the Windows number up-down control, the spin controls in Excel

## Keyboard

- [x] Up and Down step the value by `Step`. `NumberFieldTests.NumberField_ShouldStepWithTheArrowKeys_WhenFocused`
- [x] A field with a `Format` steps the same way, and the caret stays put. `NumberFieldTests.NumberField_ShouldShowTheValueInItsFormat_WhenTypedOrSteppedWithAFormat`
- [x] An arrow steps from text typed but not yet committed. `NumberFieldTests.NumberField_ShouldStepFromTheTypedText_WhenAnArrowIsPressedBeforeItIsCommitted`
- [x] Arrow presses aren't lost while updates are slow to come back. `NumberFieldTests.NumberField_ShouldKeepEveryArrowStep_WhenEachUpdateIsSlowToComeBack`
- [x] Arrows stop at `Min` and `Max`. `TbNumberField.razor`
- [x] Page Up and Page Down step by `LargeStep`, or ten steps without one, in a plain or formatted field, and change nothing in a read-only one. `NumberFieldTests.Field_ShouldTakeALargeStep_WhenPageUpOrPageDownIsPressed`, `TbNumberFieldTests.Step_ShouldTakeALargeStep_WhenPageUpOrPageDownAsksForOne`, `TbNumberFieldTests.Step_ShouldLeaveTheValue_WhenTheFieldIsReadOnly`
- [x] Enter commits the text and submits the field's form. `TbNumberField.razor`
- [x] Tab commits the text and skips the step buttons. `NumberFieldTests.NumberField_ShouldSkipItsStepButtons_WhenTabbing`, `TbNumberField.razor`
- [x] In a read-only field the arrows change nothing and the step buttons are off. `TbNumberFieldTests.Render_ShouldTurnOffTheStepButtonsAndMakeTheInputReadOnly_WhenReadOnly`, `ReadOnlyTests.ReadOnlyField_ShouldKeepItsValueButTakeFocus_WhenTheUserTriesToEditIt`
- [x] Text that isn't a number stays in the box with a message. `NumberFieldTests.NumberField_ShouldSayItNeedsANumber_WhenAnEmptyFieldGetsTextTheBrowserCannotRead`
- [x] Emptying a field whose type isn't nullable keeps the value and shows the required message, since the field needs one. `TbNumberFieldTests.Change_ShouldAskForAValueAndKeepTheOldOne_WhenANonNullableFieldIsEmptied`
- [x] `Labels` rewords the messages, with the field's label in `{0}`, and renames its buttons. `TbNumberFieldTests.Labels_ShouldWordTheMessagesWithTheLabel_WhenGiven`, `TbNumberFieldTests.Labels_ShouldNameTheButtons_WhenGiven`
- [x] A typed value outside the limits explains them and keeps the old value. `NumberFieldTests.NumberField_ShouldExplainTheLimits_WhenATypedValueIsOutsideThem`
- [x] A number typed with an exponent, such as `1e3`, is read in a field of any number type; one that comes to a fraction in a whole-number field, or to more than its type can hold, is an error. `TbNumberFieldTests.Change_ShouldReadAnExponent_WhenAnIntegerFieldIsGivenOne`, `TbNumberFieldTests.Change_ShouldReadAnExponent_WhenADecimalFieldIsGivenOne`, `TbNumberFieldTests.Change_ShouldShowAnError_WhenAnExponentGivesAFractionOrANumberPastTheType`, `TbNumberFieldTests.Change_ShouldExplainAndKeepTheText_WhenAFormattedWholeNumberFieldGetsATinyExponent`, `TbNumberFieldTests.Change_ShouldExplainAndKeepTheText_WhenATinyExponentFollowsTheCulturesOwnSeparator`
- [x] Digits of any script, such as `٣`, count as 0 to 9, typed or pasted, on a static page too, with Arabic's decimal and group signs, and beside a value that Chromium shows in Persian digits. `NumberFieldTests.NumberBox_ShouldTakeAnotherScriptsDigits_WhenTyped`, `NumberFieldTests.NumberBox_ShouldAddTheDigitOrLeaveTheValueUnreadable_WhenChromiumIsInPersian`, `NumberFieldTests.NumberBox_ShouldTakeAnotherScriptsDigitsUnlessItIsReadOnly_WhenPasted`
- [x] With a `Format`, a number typed in 0 to 9 with a plain minus, point or percent sign is read in a culture that writes others, such as Persian. `TbNumberFieldTests.Change_ShouldReadTheTextInTheFieldsCulture_WhenGivenAFormat`, `TypedTextTests.PlainNumber_ShouldReadTheShownNumberAndTheSameTypedPlainly_WhenGivenEveryCulture`
- [x] A field of any whole-number type, `byte` and `ulong` included, reads what it can hold and says it needs a number for anything else. `TbNumberFieldTests.Change_ShouldReadTheNumber_WhenTheFieldHoldsASmallWholeType`, `TbNumberFieldTests.Change_ShouldShowAnErrorInsteadOfThrowing_WhenASmallWholeTypeGetsTextItCantHold`, `TbNumberFieldTests.Change_ShouldShowAnError_WhenAWholeNumberFieldGetsAFractionTooLongForADecimal`
- [x] A value outside the limits that a static form posts or code sets explains them once the form validates, and the form doesn't submit, unless the field is disabled or read-only. `NumberFieldTests.Form_ShouldShowTheLimitAndNotSubmit_WhenAStaticPostIsPastIt`, `TbFormTests.Submit_ShouldRefuseANumberSetByCodePastItsLimit_WhenTheFieldCanBeChanged`, `TbFormTests.Submit_ShouldAllowANumberPastItsLimit_WhenTheFieldIsDisabledOrReadOnly`
- [x] A number between two steps can be typed and submitted, also in a form that keeps the browser's own checks, such as an `EditForm`, on interactive and static pages. `NumberFieldTests.Form_ShouldSubmitANumberOffTheStepAndStillStepIt_WhenItKeepsTheBrowsersChecks`, `NumberFieldTests.Form_ShouldPostValuesOffTheirSteps_WhenAStaticFormKeepsTheBrowsersChecks`
- [x] Arrows and step buttons land on the same number from a value that is off the step: the step below or above it, counting from `Min` or else from zero. A `Max` off the step still stops the buttons, where a number box stops at the last step below it. `NumberFieldTests.StepButton_ShouldLandWhereTheArrowLands_WhenTheValueIsOffTheStep`, `TbNumberFieldTests.Click_ShouldLandOnTheStepCountedFromMin_WhenTheValueIsOffTheStep`

## Pointer

- [x] A step button changes the value by `Step`. `TbNumberFieldTests.Click_ShouldStepTheValue_WhenAStepButtonIsClicked`
- [x] With `Clearable`, a button empties a field that can be empty and focuses its input; it shows only for a number that can change, not on a static page, and a field too narrow for it and the step buttons hides the step buttons. `TbNumberFieldTests.Clear_ShouldEmptyTheFieldAndFocusIt_WhenClicked`, `TbNumberFieldTests.Render_ShouldShowTheClearButtonOnlyForANumberThatCanChange_WhenClearable`, `TbNumberFieldTests.Render_ShouldLeaveOutTheClearButton_WhenThePageIsStatic`, `NumberFieldTests.NumberField_ShouldHideItsStepButtons_WhenTheClearButtonTakesTheirRoom`
- [x] A step button stops at the limit and turns off there. `TbNumberFieldTests.Click_ShouldStopAtTheLimitAndDisableTheButton_WhenAStepWouldPassIt`
- [x] A step in an empty field starts from the minimum. `TbNumberFieldTests.Click_ShouldStartFromTheMinimum_WhenTheFieldIsEmpty`
- [x] A step button doesn't submit the form. `TbButtonBase.cs`
- [x] The step buttons sit at the box's two edges, outside the `Start` and `End` content, so a prefix reads with the number and not with the minus button. `TbNumberFieldTests.Render_ShouldKeepStartAndEndNextToTheNumber_WhenTheFieldHasStepButtons`
- [x] Clicking the label focuses the input. `TbFieldBase.razor`
- [x] Holding a step button keeps stepping, faster the longer it's held. The field shows each step, the value changes once when the button is let go, and the click that ends the hold adds no step. `NumberFieldTests.StepButton_ShouldKeepSteppingAndChangeTheValueOnce_WhenHeldAndLetGo`, `TbNumberFieldTests.Step_ShouldShowEachHeldStepAndChangeTheValueOnce_WhenAStepButtonIsHeldAndLetGo`
- [x] A hold pauses while the pointer is off the button and goes on when it's back. `NumberFieldTests.StepButton_ShouldPauseWhileThePointerIsOffIt_WhenHeld`
- [x] A hold ends when the field turns off, and doesn't start again if the field turns back on before the button is let go. `NumberFieldTests.StepButton_ShouldStopStepping_WhenTheFieldTurnsOffAndOnDuringAHold`
- [x] While the field is off or read only, a hold that began before leaves its value alone, and when the app sets a value during a hold, the steps go on from it. `TbNumberFieldTests.Step_ShouldLeaveTheValue_WhenTheFieldTurnsOffOrReadOnlyWhileAStepButtonIsHeld`, `TbNumberFieldTests.Step_ShouldGoOnFromTheAppsValue_WhenTheAppSetsOneWhileAStepButtonIsHeld`
- [x] Clicking anywhere in the box outside its controls, such as its padding, focuses the input, also when something around the field can take the focus itself, such as a tab's or a dock's panel. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsPressed`, `FieldBoxTests.Box_ShouldFocusItsInput_WhenSomethingAroundTheFieldCanTakeTheFocusToo`
- [x] Scrolling the wheel over a focused field leaves its value alone, though Chromium's own number box would step it. `NumberFieldTests.NumberField_ShouldKeepItsValue_WhenTheWheelTurnsOverItWhileFocused`
- [x] A field too narrow for its step buttons and about four digits hides them until it has room, on interactive, static and prerendered pages. `NumberFieldTests.NumberField_ShouldHideItsStepButtonsUntilThereIsRoom_WhenItsColumnIsTooNarrowForThem`, `NumberFieldTests.NumberField_ShouldHideItsStepButtons_WhenItsColumnNarrowedWhileItWasHidden`, `NumberFieldTests.NumberField_ShouldHideItsStepButtonsUntilThereIsRoom_WhenTheNarrowPageIsStatic`, `FormTests.NumberField_ShouldKeepItsStepButtonsHidden_WhenAnEnhancedPostUpdatesItsNarrowPage`
- [x] A field added while a style sheet is loading doesn't make WebKit report a `ResizeObserver` loop, which apps may log as an error. `NumberFieldTests.NumberField_ShouldCauseNoResizeLoopError_WhenItIsAddedWhileAStyleSheetLoads`
- [x] `Placeholder` shows in the empty input, whether or not the field has a `Format`. `TbNumberFieldTests.Render_ShouldShowThePlaceholderInTheInput_WhenOneIsSet`

## Touch

- [x] A tap on the box's padding focuses the input in Chromium and Firefox. `FieldBoxTests.Box_ShouldFocusItsInput_WhenItsPaddingIsTapped`
- [ ] A tap on the box's padding focuses the input in Safari too. Playwright's WebKit gives a tap beside a step button to the button. UNCONFIRMED
- [x] The step buttons are plain buttons, so a tap is a click. `TbNumberField.razor`
- [x] A field with a `Format` asks for the decimal keyboard. `TbNumberFieldTests.Render_ShouldBeASpinButtonShowingTheFormattedValue_WhenGivenAFormat`
- [ ] The on-screen keyboard offers a minus sign when the field allows negative numbers. UNCONFIRMED
- [ ] Quick taps on a step button step each time without zooming the page. UNCONFIRMED

## Focus

- [x] Clicking a step button leaves focus in the input, or moves it there, as the browser's own spinner does. `NumberFieldTests.StepButton_ShouldMoveFocusToTheInput_WhenClicked`, `NumberFieldTests.StepButton_ShouldLeaveFocusInTheInput_WhenItReachesALimitAndTurnsOff`, `NumberFieldTests.StepButton_ShouldLeaveFocusInTheInput_WhenPressedAfterTurningOff`
- [x] Clicking a step button that is on first commits text typed in the input, and leaves unedited text alone. `NumberFieldTests.StepButton_ShouldStepFromTheTypedText_WhenClickedBeforeItIsCommitted`, `NumberFieldTests.StepButton_ShouldKeepTheValueAsItIs_WhenFocusLeavesAPlainFieldThatRoundsItsText`
- [x] Clicking a step button that turned off at a limit commits text typed in the input without stepping, a touch there doesn't step even when held, and a press elsewhere in the box doesn't commit. `NumberFieldTests.StepButton_ShouldCommitTheTypedText_WhenPressedAfterTurningOff`, `NumberFieldTests.StepButton_ShouldNotStep_WhenHeldByATouchAfterTurningOff`, `NumberFieldTests.StepButton_ShouldNotStep_WhenTappedWhileOffInWebAssembly`, `NumberFieldTests.Box_ShouldLeaveTypedTextUncommitted_WhenItsPaddingIsPressed`
- [x] A second click, or leaving the field, before the first one renders doesn't lose the step. `NumberFieldTests.StepButton_ShouldKeepBothSteps_WhenASecondPressComesBeforeTheFirstRenders`, `NumberFieldTests.StepButton_ShouldKeepItsStep_WhenFocusLeavesBeforeTheStepRenders`
- [x] Tapping a step button doesn't move focus to the input, so the on-screen keyboard doesn't open. That includes a turned-off button where touch is the main pointer, but not on a touch laptop. `NumberFieldTests.StepButton_ShouldLeaveFocusAlone_WhenTapped`, `NumberFieldTests.StepButton_ShouldLeaveTheInputUnfocused_WhenTappedAfterTurningOff`
- [x] A disabled field can't take focus. `TbNumberField.razor`
- [x] A read-only field takes focus. `ReadOnlyTests.ReadOnlyField_ShouldKeepItsValueButTakeFocus_WhenTheUserTriesToEditIt`
- [x] `FocusAsync` moves focus to the input. `FieldFocusTests.FocusAsync_ShouldMoveFocusToTheFieldsInput_WhenCalled`
- [x] The whole box shows the focus ring while focus is inside it. `trailblazor.css`
- [x] In forced colors, the box keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, typed text counts one `change` once it's committed, when the field is left or Enter is pressed, not one for each key, even with `UpdateOnInput`; text typed back to what it was, a value the app sets, a form reset or a smart paste counts nothing. Each step of its buttons or arrow keys counts one, and a held button counts once, when it's let go. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`, `FieldTelemetryTests.NumberField_ShouldCountEachStepAndAHeldButtonOnceWhenLetGo_WhenTheUserSteps`

## Not applicable

- Home and End: optional in the pattern, and the browser's number box doesn't use them to step either.
- The browser's own spinners: hidden, since the field draws its own step buttons.
