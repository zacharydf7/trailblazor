# Duration field

Pattern: [Spinbutton](https://www.w3.org/WAI/ARIA/apg/patterns/spinbutton/), on a text box that holds the duration in words

Familiar apps: the time worked in a timesheet such as Harvest or Toggl, the estimate on a task in Jira, a lap time

## Keyboard

- [x] Typing a duration in the app's words, such as `2 h 30 min`, `2 hours 30 minutes` or `90 min`, a bare number of hours, such as `1.5`, or TimeSpan's own form, such as `2:30` or `1.02:30`, sets it once the field is left or Enter is pressed. `TbDurationFieldTests.Change_ShouldReadTheDuration_WhenTypedInWordsInHoursOrInTimeSpansForm`, `DurationFieldTests.Helper_ShouldCommitTheText_WhenEntered`
- [x] Numbers are read in the field's `Culture`, such as `1,5 h` in German, and the unit words in the app's language. `TbDurationFieldTests.Change_ShouldReadNumbersInTheFieldsCulture_WhenGivenOne`, `TbDurationFieldTests.Render_ShouldWriteSayAndReadTheAppsWords_WhenTheAppIsInAnotherLanguage`
- [x] A duration can be typed in any script's digits. `TbDurationFieldTests.Change_ShouldReadNumbersInTheFieldsCulture_WhenGivenOne`
- [x] What the field writes and says reads back in every language Trailblazor is translated into. `TbDurationFieldTests.Change_ShouldReadBackWhatTheFieldWritesAndSays_WhenTheAppIsInAnyLanguageItShips`
- [x] A typed duration rounds to the nearest minute, or to the nearest second with `ShowSeconds`. `TbDurationFieldTests.Change_ShouldReadTheDuration_WhenTypedInWordsInHoursOrInTimeSpansForm`, `TbDurationFieldTests.Change_ShouldKeepTheSeconds_WhenShowSecondsIsSet`
- [x] Up and Down step the duration by `Step`. `DurationFieldTests.DurationField_ShouldStepWithTheArrowKeys_WhenFocused`, `TbDurationFieldTests.KeyDown_ShouldStepByTheStep_WhenAnArrowIsPressedAndTheFieldIsntReadOnly`
- [x] From a duration off the step, the arrows land on the step above or below it, counted from `Min`. `TbDurationFieldTests.KeyDown_ShouldLandOnTheStep_WhenTheDurationIsOffIt`
- [x] The arrows stop at `Min` and `Max`, and an empty field steps from `Min`, or from zero without one. `TbDurationFieldTests.KeyDown_ShouldStopAtTheLimit_WhenAStepWouldPassIt`, `TbDurationFieldTests.KeyDown_ShouldStepFromTheMinimum_WhenTheFieldIsEmpty`
- [x] An arrow steps from text typed but not yet committed, and leaves unedited text alone, so a duration the box shows rounded keeps its seconds. `DurationFieldTests.DurationField_ShouldStepFromTheTypedText_WhenAnArrowIsPressedBeforeItIsCommitted`, `DurationFieldTests.DurationField_ShouldStepFromTheDurationItHolds_WhenTheShownTextIsRounded`
- [x] Page Up and Page Down step by `LargeStep`, or an hour without one, or ten steps when `Step` is an hour or more. `DurationFieldTests.DurationField_ShouldTakeALargeStep_WhenPageUpOrPageDownIsPressed`, `TbDurationFieldTests.Step_ShouldTakeALargeStep_WhenPageUpOrPageDownAsksForOne`
- [x] In a read-only field the keys change nothing. `TbDurationFieldTests.KeyDown_ShouldStepByTheStep_WhenAnArrowIsPressedAndTheFieldIsntReadOnly`, `TbDurationFieldTests.Step_ShouldLeaveTheDuration_WhenTheFieldIsReadOnly`
- [x] The arrows change nothing while an input method is composing. `TbDurationFieldTests.KeyDown_ShouldLeaveTheDuration_WhenAnImeIsComposing`
- [x] Text that isn't a duration stays in the box with a message that gives an example in the field's own words, and the bound value doesn't change. `TbDurationFieldTests.Change_ShouldExplainAndKeepTheText_WhenTheTextIsntADuration`
- [x] A typed duration outside the limits explains them and keeps the old value; `Min` defaults to zero, so a negative duration does too. `TbDurationFieldTests.Change_ShouldExplainTheLimitsAndKeepTheValue_WhenATypedDurationIsOutsideThem`, `TbDurationFieldTests.Change_ShouldRefuseANegativeDuration_WhenMinIsLeftAtZero`
- [x] A duration your code sets past a limit explains it once the form validates, and the form doesn't submit. `TbDurationFieldTests.Submit_ShouldExplainALimitAndRefuse_WhenTheAppSetADurationPastIt`
- [x] `Labels` rewords the messages, with the field's label in `{0}`. `TbDurationFieldTests.Labels_ShouldWordTheMessagesWithTheLabel_WhenGiven`
- [x] A nullable field clears to null; a required one then asks for a duration, and so does a field that can't be empty, which keeps its value. `TbDurationFieldTests.Change_ShouldClearTheValue_WhenANullableFieldIsEmptied`, `TbDurationFieldTests.Required_ShouldAskForADuration_WhenANullableFieldIsEmptied`, `TbDurationFieldTests.Change_ShouldAskForADuration_WhenANonNullableFieldIsEmptied`
- [x] A form reset puts the duration back and takes its message away. `TbDurationFieldTests.Reset_ShouldPutTheDurationBack_WhenTheFormResets`
- [x] Enter commits the text and submits the field's form. `TbDurationField.razor`

## Pointer

- [x] Clicking the label focuses the input. `TbFieldBase.razor`
- [x] `Clearable` shows a button that empties the field and moves focus to it, and needs a `TimeSpan?`. `TbDurationFieldTests.Clear_ShouldEmptyTheField_WhenTheClearButtonIsClicked`, `TbDurationFieldTests.Render_ShouldThrow_WhenAClearableFieldsTypeIsNotNullable`
- [x] Clicking anywhere in the box outside its controls focuses the input. `field-box.js`
- [x] `Placeholder` shows in the empty input. `TbDurationFieldTests.Clear_ShouldEmptyTheField_WhenTheClearButtonIsClicked`

## Touch

- [ ] The on-screen keyboard offers letters for the unit words and digits. UNCONFIRMED

## Focus

- [x] The box is a text box with the `spinbutton` role, named by the label. It gives the duration in whole seconds as `aria-valuenow`, the limits as `aria-valuemin` and `aria-valuemax`, and the duration in words, such as "2 hours 30 minutes", as `aria-valuetext`, with each unit's one-form for 1. `TbDurationFieldTests.Render_ShouldBeASpinButtonThatSaysTheDurationInWords_WhenInteractive`, `TbDurationFieldTests.Render_ShouldWriteAndSayTheUnitsItShows_WhenShowDaysOrShowSecondsIsSet`
- [x] Text it can't read has no `aria-valuenow`, and its `aria-valuetext` is the text. `TbDurationFieldTests.Change_ShouldExplainAndKeepTheText_WhenTheTextIsntADuration`
- [x] A static form posts the duration from a plain text box in TimeSpan's own form. In a form that keeps the browser's checks, such as an `EditForm`, the browser holds the box to that form, so a bare number, which .NET reads as days, doesn't post; a `TbForm` turns those checks off. The server checks the post against `Min` and `Max`. `TbDurationFieldTests.Render_ShouldBeATextBoxInTimeSpansOwnForm_WhenStatic`, `DurationFieldTests.Helper_ShouldPostTheText_WhenTheFieldIsStatic`, `DurationFieldTests.Form_ShouldStopABareNumber_WhenAStaticFormPostsIt`, `DurationFieldTests.Form_ShouldShowTheLimitAndNotSubmit_WhenAStaticPostIsPastIt`
- [x] A disabled field can't take focus, and a read-only one can. `TbDurationField.razor`
- [x] `FocusAsync` moves focus to the input. `TbDurationField.razor`
- [x] In forced colors, the box keeps its border. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, each step of the arrow keys or Page Up and Page Down counts one `change`, and typed text counts one once it's committed; a duration the app sets counts nothing. `TbDurationFieldTests.Telemetry_ShouldCountEachStepAndATypedDurationOnce_WhenTheUserChangesIt`, `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`

## Not applicable

- Home and End: optional in the pattern, and they move the caret in the box, which holds typed text, as in the number field.
- Step buttons: the arrow keys step the duration, and a pointer or touch user types it.
- Segmented boxes for days, hours and minutes: one text box takes a duration typed any way, such as `90 min`, and pastes as text.
