# Recurrence editor

Pattern: none for the whole; a `fieldset` of labeled fields, each following its own pattern: a [select](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/) for how often, a number field for the interval, [toggle buttons](https://www.w3.org/WAI/ARIA/apg/patterns/button/) for the weekdays and [radio groups](https://www.w3.org/WAI/ARIA/apg/patterns/radio/) for the monthly choice and the end

Familiar apps: Google Calendar's "Custom recurrence" dialog, Outlook's "Make recurring" form, Apple Calendar's custom repeat

## Keyboard

- [x] Tab moves through the editor's fields, and each works with its own keys: the select opens with Down Arrow, the radio groups choose with the arrow keys, and the number fields take typing. `RecurrenceEditorTests.Keys_ShouldBuildAMonthlyRuleWithAnEnd_WhenEachFieldIsUsedFromTheKeyboard`
- [x] Space presses or releases the focused weekday, and Left and Right Arrow move between the weekdays. `RecurrenceEditorTests.Keys_ShouldPressAndReleaseWeekdays_WhenSpaceIsPressedOnThem`
- [x] Choosing weekly presses the start date's weekday; choosing monthly starts on the start date's day of the month, and the weekday choice on its place in the month. `TbRecurrenceEditorTests.SetFrequencyAsync_ShouldStartOnTheStartDatesWeekday_WhenWeeklyIsChosen`, `TbRecurrenceEditorTests.Editor_ShouldBuildMonthlyRules_WhenADayOrAWeekdayOfTheMonthIsChosen`
- [x] Each change writes the rule as an RRULE string through `ValueChanged`, weekdays from Monday. `TbRecurrenceEditorTests.Editor_ShouldBuildAWeeklyRule_WhenItsWeekdaysIntervalAndCountAreSet`
- [x] "Doesn't repeat" writes null and hides the other fields. `TbRecurrenceEditorTests.SetFrequencyAsync_ShouldClearTheRule_WhenDoesNotRepeatIsChosen`, `TbRecurrenceEditorTests.Render_ShouldBeAFieldsetNamedByItsLegendWithOnlyTheFrequency_WhenTheEventDoesNotRepeat`
- [x] An end date is the last moment of that day, in UTC with a `TimeZone`, or as a floating time without one. `TbRecurrenceEditorTests.EndOnAsync_ShouldEndAtTheLastMomentOfTheDay_WhenGivenAZoneOrNone`, `RecurrenceEditorTests.Helpers_ShouldEndTheSeriesOnADate_WhenEndOnAsyncIsGivenOne`
- [x] Every rule the editor builds reads back into the same fields and writes the same rule. `TbRecurrenceEditorTests.Editor_ShouldWriteTheRuleItRead_WhenAChangeIsUndone`
- [x] A rule with parts the editor can't show keeps them, with a note, until a change writes the rule without them. `TbRecurrenceEditorTests.Editor_ShouldNoteAndThenDropThePartsItCantShow_WhenTheRuleHasThemAndIsChanged`
- [x] A read-only editor keeps its rule whatever is pressed, its weekday buttons marked `aria-disabled` but still focusable. `TbRecurrenceEditorTests.Editor_ShouldKeepItsRule_WhenItIsReadOnly`
- [x] An end read from the rule is written back unchanged until the user changes the end, even without a `TimeZone`. `TbRecurrenceEditorTests.Editor_ShouldKeepTheEndItRead_WhenNoZoneIsGivenAndAChangeIsUndone`
- [x] Emptying the end date keeps the last end in the rule, and the field says "End date is required." `TbRecurrenceEditorTests.Editor_ShouldKeepTheLastEndAndAskForADate_WhenTheEndDateIsEmptied`
- [x] An emptied end date comes back when the form resets, and when the event is set to not repeat and then to repeat again. `TbRecurrenceEditorTests.Reset_ShouldBringBackTheEndDate_WhenItWasEmptied`, `TbRecurrenceEditorTests.SetFrequencyAsync_ShouldBringBackTheEndDate_WhenItWasEmptiedAndTheEventRepeatsAgain`
- [x] A rule set to null, or to one it can't read, starts the fields afresh, so nothing of the rule before is kept. `TbRecurrenceEditorTests.SetFrequencyAsync_ShouldStartAfresh_WhenTheAppGaveAnotherEventsEmptyOrUnreadableRule`

## Pointer

- [x] Clicking a weekday presses or releases it. `TbToggleItem.razor`
- [x] Clicking a field's label focuses the field. `TbFieldBase.razor`
- [x] Its label and helper text are the size of a text field's. `FieldSizeTests.HelperText_ShouldMatchATextFields_WhenTheFieldHasARootOfItsOwn`

## Touch

- [x] The weekday buttons are large enough to tap on a phone, at 24 by 24 CSS pixels or more. `RecurrenceEditorTests.Weekdays_ShouldShareOneRowUnlessTheirNamesAreTooLong_WhenTheWindowIsPhoneSized`
- [x] On a phone the seven weekdays share one row in equal widths, giving up some padding, and wrap only when the culture's short day names are too long for that. `RecurrenceEditorTests.Weekdays_ShouldShareOneRowUnlessTheirNamesAreTooLong_WhenTheWindowIsPhoneSized`

## Focus

- [x] The editor is a `fieldset` named by its `legend`, with each field inside labeled, and each weekday button named by the weekday's full name with `aria-pressed`. `TbRecurrenceEditorTests.Render_ShouldBeAFieldsetNamedByItsLegendWithOnlyTheFrequency_WhenTheEventDoesNotRepeat`, `TbRecurrenceEditorTests.SetFrequencyAsync_ShouldStartOnTheStartDatesWeekday_WhenWeeklyIsChosen`
- [x] `FirstDayOfWeek`, or else the culture, sets the first weekday button. `TbRecurrenceEditorTests.Render_ShouldStartTheWeekdaysOnTheFirstDayOfTheWeek_WhenOneIsGiven`
- [x] A disabled editor disables the group and every field in it. `TbRecurrenceEditorTests.Render_ShouldDisableEveryChoice_WhenDisabled`
- [x] In a form, a rule it can't read shows "The repeat rule can't be read." and stops the submit, and a required editor without a rule asks for one and sets `aria-invalid`. `TbRecurrenceEditorTests.Submit_ShouldSayTheRuleCantBeRead_WhenTheAppGaveOneTheEditorCantRead`, `TbRecurrenceEditorTests.Submit_ShouldAskForARule_WhenRequiredAndTheEventDoesNotRepeat`
- [x] In a form, a rule that ends before `StartDate` shows "The end date must be … or later." and stops the submit, such as one the app gave before the event moved. Without a `TimeZone`, an end in UTC on the day before the start still goes through, since it can already be the start's day where the series is. `TbRecurrenceEditorTests.Submit_ShouldRefuseARuleThatEndsBeforeTheSeriesStarts_WhenTheAppGaveIt`
- [x] The fields inside are hidden from the page's form, so the form tracks the editor's value alone, and an inner field's own error doesn't stop the submit. `TbRecurrenceEditorTests.Submit_ShouldTrackOnlyTheRuleAndIgnoreTheInnerFields_WhenInAnEditForm`
- [x] `FocusAsync` moves focus to the choice of how often. `TbRecurrenceEditor.cs`
- [x] In forced colors, each field keeps its box. `ForcedColorsTests.Example_ShouldBoxEachField_WhenColorsAreForced`

## Telemetry

- [x] With a `TelemetryName`, each change to the rule counts one `change`, whichever field made it. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`

## Styles

Nothing of its own beyond laying out its rows: its styles are in `trailblazor.css`.

## Not applicable

- Hourly, minutely and secondly rules: calendar apps don't offer them, and `Recurrence` doesn't read them.
- Several days of the month, or months of a year, in one rule: an accepted gap, as in Google Calendar's form. The editor keeps such parts and notes them.
- A summary sentence such as "Every 2 weeks on Monday": the fields say it, and an app can write one from `Recurrence`.
