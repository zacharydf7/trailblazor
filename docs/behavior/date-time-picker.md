# Date-time picker

Pattern: a date box with the date picker dialog, beside a time box with a combobox list of times, in a group with a
label, help and messages; the browser's own date and time input before the page is interactive

Familiar apps: the start of a calendar event, a ride or shuttle booking

## Keyboard

- [x] Typing a date in the field's format keeps the time, and filling the time keeps the date. A new value from the parent, or a form reset, replaces what was typed. `TbDateTimePickerTests.Render_ShouldDropTypedText_WhenTheParentSetsANewValue`, `TbDateTimePickerTests.Reset_ShouldDropTypedText_WhenTheFormResets`, `TbDateTimePickerTests.Change_ShouldKeepTheTime_WhenADateIsTyped`, `TbDateTimePickerTests.Change_ShouldKeepTheDate_WhenATimeIsGiven`, `DateTimePickerTests.Picker_ShouldKeepTheDate_WhenTheTimeBoxIsFilled`
- [x] A typed date may leave out leading zeros. `TbDateTimePickerTests.Change_ShouldReadTheDate_WhenItLeavesOutLeadingZeros`
- [x] A date with no time is midnight, or the day's first listed time when midnight can't be chosen, or midnight with a message when the day has none; a time given first waits in its box for a date. `TbDateTimePickerTests.Change_ShouldTakeTheFirstListedTimeOrMidnight_WhenADateWithNoTimeStartsBeforeMin`, `TbDateTimePickerTests.Change_ShouldBeMidnight_WhenADateIsTypedWithNoTime`, `TbDateTimePickerTests.Change_ShouldWaitForADate_WhenATimeIsGivenFirst`
- [x] Clearing the date clears the value and keeps the time in its box; clearing the time makes it midnight or the day's first listed time, as for a date with no time. `TbDateTimePickerTests.Change_ShouldClearTheValueAndKeepTheTime_WhenTheDateIsCleared`, `TbDateTimePickerTests.Change_ShouldBeMidnight_WhenTheTimeIsCleared`
- [x] A date that can't be read, or that IsDateDisabled rules out, shows a message, keeps the value and marks only the date box invalid; fixing it takes the message back. `TbDateTimePickerTests.Change_ShouldShowAMessageAndKeepTheValue_WhenTheDateCantBeRead`, `TbDateTimePickerTests.Change_ShouldRefuseTheDate_WhenIsDateDisabledRulesItOut`, `TbDateTimePickerTests.Change_ShouldTakeBackTheMessage_WhenTheDateIsFixed`
- [x] A value before the earliest or after the latest shows a message naming the limits; one on a limit shows none. Choosing a day on which the time is outside the limits keeps the time and shows the message. `TbDateTimePickerTests.Change_ShouldKeepTheTimeWithAMessage_WhenItCantBeChosenOnTheNewDay`, `TbDateTimePickerTests.Change_ShouldShowAMessage_WhenTheValueIsOutsideTheLimits`, `TbDateTimePickerTests.Change_ShouldShowNoMessage_WhenTheValueIsOnTheLimit`
- [x] A typed time that `IsTimeDisabled` rules out shows a message. A `DateTimeOffset` reaches it in the zone the picker shows. `TbDateTimePickerTests.IsTimeDisabled_ShouldLeaveTheTimeOutOfTheListAndRefuseItTyped_WhenItRulesOneOut`, `TbDateTimePickerTests.IsTimeDisabled_ShouldGetTheTimeInTheShownZone_WhenGivenADateTimeOffset`
- [x] Enter on the calendar button opens the calendar on the chosen day; arrows move and Enter picks, keeping the time and returning focus to the button. `DateTimePickerTests.Picker_ShouldPickADayWithTheKeysAndKeepTheTime_WhenTheCalendarButtonIsPressed`
- [x] The time box reads a time in the culture's form or in 24-hour form, and shows it in the culture's form. `TbDateTimePickerTests.Change_ShouldReadTheTime_WhenTypedInTheCulturesFormOrIn24HourForm`, `TbDateTimePickerTests.Render_ShouldShowTheDateAndTimeInTheirBoxes_WhenGivenAValue`, `TbDateTimePickerTests.Change_ShouldShowAndReadTwentyFourHourTimes_WhenTheCultureWritesThem`, `DateTimePickerTests.ChooseAsync_ShouldSetMidnight_WhenTheCultureWritesTwentyFourHourTimes`
- [x] Typing the field's current date or time in another form, such as "1/1/26" or "9 am", rewrites it in the field's format. `RefusedValuesTests.Fill_ShouldShowTheFieldsFormat_WhenTheSameDateOrTimeIsTypedAnotherWay`
- [x] Down in the time box opens its list on the chosen time; Down moves, and Enter picks a time, keeping the date and leaving focus in the box. `DateTimePickerTests.Picker_ShouldKeepTheDateAndPickTheTime_WhenTheTimeBoxsListIsUsedWithTheKeys`
- [x] Tab moves from the date box to the calendar button, then to the time box, which is named after the label. `DateTimePickerTests.Picker_ShouldMoveFromTheDateToTheCalendarButtonToTheTime_WhenTabIsPressed`
- [x] A DateTime keeps its kind. `TbDateTimePickerTests.Change_ShouldKeepTheKind_WhenTheDateTimeIsUtc`
- [x] A DateTimeOffset shows in the shared zone (the picker's own TimeZone, then a cascaded zone, then the app's, then the TimeProvider's local zone), and a chosen value takes that zone's offset for its date. `TbDateTimePickerTests.Change_ShouldShowAndSetTheTimeInTheCascadedZone_WhenOneIsCascaded`, `TbDateTimePickerTests.Change_ShouldShowAndSetTheTimeInTheAppsZone_WhenTheOptionsGiveOne`, `TbDateTimePickerTests.TimeZone_ShouldWin_WhenAZoneIsAlsoCascadedAndInTheOptions`, `TbDateTimePickerTests.Change_ShouldTakeTheOffsetOfTheAppsTimeZone_WhenTheFirstValueIsChosen`, `TbDateTimePickerTests.Change_ShouldTakeTheZonesOffsetForThatDate_WhenGivenATimeZone`
- [x] On a day the clocks change, a chosen time they skip moves past the gap by its length (2:30 becomes 3:30), and a chosen time they repeat is the first one, in daylight time, following RFC 5545. `TbDateTimePickerTests.Change_ShouldTakeTheFirstTimeOrMovePastTheGap_WhenTheClocksChangeAtTheChosenTime`

## Pointer

- [x] Clicking a day sets the date and keeps the time; days outside Min and Max are marked unavailable. `TbDateTimePickerTests.Pick_ShouldSetTheDateAndKeepTheTime_WhenADayIsClicked`, `TbDateTimePickerTests.Render_ShouldLimitTheCalendarToTheDaysOfMinAndMax_WhenGivenThem`
- [x] The clear button clears both boxes and moves focus to the date box. `TbDateTimePickerTests.Clear_ShouldClearBothBoxesAndFocusTheDateBox_WhenPressed`
- [x] The clock button opens the list of times with focus kept in the time box, and clicking a time sets it on the chosen day; the list holds a time for each step, or each half hour with no step, the chosen one selected. `DateTimePickerTests.Picker_ShouldPickTheClickedTime_WhenTheClockButtonOpensTheList`, `TbDateTimePickerTests.Click_ShouldSetTheTimeOnTheChosenDay_WhenATimeInTheListIsClicked`, `TbDateTimePickerTests.Render_ShouldListATimeForEachHalfHourWithTheChosenOneSelected_WhenInteractive`, `TbDateTimePickerTests.Render_ShouldListATimeForEachStep_WhenGivenAStep`
- [x] Once a day is chosen, or typed beside a time that can't be read, the list leaves out the times that `Min`, `Max` or `IsTimeDisabled` rule out on it, and says so when that leaves none. `TbDateTimePickerTests.Render_ShouldListTheTypedDaysTimes_WhenTheTimeCantBeRead`, `TbDateTimePickerTests.Render_ShouldSayThereIsNothingToChoose_WhenNoTimeFitsTheDay`, `TbDateTimePickerTests.Render_ShouldListTheTimesADateTimeOffsetCanHold_WhenTheDayIsItsFirstOrLast`, `TbDateTimePickerTests.Render_ShouldListOnlyTheTimesThatFitTheChosenDay_WhenGivenMinAndMax`, `TbDateTimePickerTests.Render_ShouldListTheTimesThatFitInTheShownZone_WhenGivenADateTimeOffset`, `TbDateTimePickerTests.IsTimeDisabled_ShouldLeaveTheTimeOutOfTheListAndRefuseItTyped_WhenItRulesOneOut`
- [x] A disabled or read-only picker turns off its calendar button and has no clock button. `TbDateTimePickerTests.Render_ShouldTurnOffTheCalendarButton_WhenTheFieldIsTurnedOff`

## Touch

- [ ] Tapping the clock button opens the list of times, and tapping a time picks it. UNCONFIRMED
- [x] In a short window, as at 400% zoom, the list of times opens above the box when there's more room there, and shrinks to the room on that side and scrolls. The test uses the time picker, whose list of times this is. `CrampedListTests.List_ShouldFitTheRoomierSideAndScrollToItsLastOption_WhenNeitherSideHasRoomForAll`

## Focus

- [x] A control outside the picker that takes focus after the picker starts to close keeps it, as with a popover. `popover.js`
- [x] `@bind-Open` opens and closes the calendar from code and reports the user closing it. Only a new value from the parent opens or closes it. `PickersOpenTests.Picker_ShouldOpenFromCodeAndReportAClose_WhenItsOpenIsBound`, `TbDateTimePickerTests.Open_ShouldFollowOnlyANewValueFromTheParent_WhenTheUserClosesTheCalendar`
- [x] The label names the group, and each box adds "Date" or "Time". `TbDateTimePickerTests.Render_ShouldNameEachBoxAfterTheLabel_WhenInteractive`
- [x] The date box is as wide as its longest date in characters, and the time box as wide as its widest times as the font draws them, so a day period such as PM or 오후 fits in any font without taking room the date box needs. `GridCellsTests.CellEditor_ShouldShowItsWholeTextAndButton_WhenADateOrTimeColumnHasNoWidth`, `DateTimePickerTests.Picker_ShouldShowTheWholeTime_WhenItsDayPeriodIsWiderThanItsDigits`
- [x] The date box is also as wide as its placeholder, such as MM/DD/YYYY or the app's own, while the field has room for it. `DateTimePickerTests.Picker_ShouldShowTheWholePlaceholder_WhenItIsLongerThanAnyDate`, `DateTimePickerTests.Picker_ShouldShowTheWholePlaceholder_WhenItsDocsExampleIsShownOnADesktopOrAPhone`
- [x] In a field too narrow for both boxes at that width, as on a phone, the date box gives way, so the time box and the buttons stay inside the field. `DateTimePickerTests.Picker_ShouldKeepItsBoxesAndButtonsInsideTheField_WhenItsContainerIsNarrow`, `DateTimePickerTests.Picker_ShouldShowTheWholeLongDate_WhenItsFieldIsCentered`, `DocsSiteTests.ComponentPage_ShouldFitThePageWidthAndKeepControlsApart_WhenTheScreenIsAPhone`
- [x] A step that isn't a whole number of minutes adds seconds to the time box. `TbDateTimePickerTests.Render_ShouldShowSeconds_WhenTheStepIsUnderAMinute`
- [x] A static page shows the browser's own date and time box, named by the label, and a static form posts the value with no offset, which Blazor reads in the server's time zone. `TbDateTimePickerTests.Render_ShouldShowTheBrowsersDateAndTimeBox_WhenStatic`, `DateTimePickerTests.ChooseAsync_ShouldPostTheValue_WhenThePickerIsStatic`
- [x] `Start` and `End` content sit in the box before the date box and after the time box, with `End` after the field's own buttons, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] `ShowWeekNumbers` numbers the calendar's weeks, as on the calendar. `TbDateTimePickerTests.ShowWeekNumbers_ShouldShowThemInTheCalendar_WhenSet`
- [x] `FirstDayOfWeek` starts the calendar's weeks on that day in place of the culture's. `TbDateTimePickerTests.FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet`
- [x] `DayTemplate` adds content under each day of the calendar, which describes the day and leaves its name and its disabled and selected states as they were. `TbDateTimePickerTests.DayTemplate_ShouldShowUnderTheDayAndKeepItsNameAndState_WhenGiven`
- [x] An empty field's calendar opens on `DefaultMonth`, or today's month without one, or on the nearest month `Min` and `Max` allow when they rule that out, and shows it again after closing or a clear. `TbDateTimePickerTests.DefaultMonth_ShouldShowAgainOnlyWhileTheFieldIsEmpty_WhenTheCalendarClosesOrTheTimeIsCleared`, `TbDateTimePickerTests.Clear_ShouldShowTheDefaultMonthOrTodays_WhenTheFieldStartedWithADate`, `TbDateTimePickerTests.Calendar_ShouldShowTodaysMonthAgain_WhenTheAppTakesTheDateAway`, `TbDateTimePickerTests.Render_ShouldLimitTheCalendarToTheDaysOfMinAndMax_WhenGivenThem`, `TbCalendarTests.Render_ShouldOpenOnTheNearestAllowedDay_WhenTodayIsBeforeMin`
- [x] `MonthChanged` reports each month the calendar shows, once the page is interactive, as it pages and as closing shows the chosen month again. `TbDateTimePickerTests.MonthChanged_ShouldReportEachMonthShown_WhenTheCalendarPagesAndCloses`
- [x] In forced colors, the calendar and the list of times each have a border on every side, which sets them off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the chosen day takes the system's highlight, as in the calendar it shows, and the active time keeps its outline, which the time picker's list shares. `CalendarTests.Calendar_ShouldDrawTheChosenDayInTheSystemHighlight_WhenColorsAreForced`, `TimePickerTests.ActiveTime_ShouldKeepItsOutline_WhenColorsAreForced`
- [x] The chosen day in its calendar says "selected" in its name. `TbCalendarTests.TbCalendar_ShouldSayTheDayIsSelected_WhenItIsTheValue`, `DateTimePickerTests.Picker_ShouldPickADayWithTheKeysAndKeepTheTime_WhenTheCalendarButtonIsPressed`
- [x] The calendar and clock buttons are described by the field's label, so several pickers' buttons can be told apart. `TbDateTimePickerTests.Render_ShouldDescribeTheCalendarAndClockButtonsByTheFieldsLabel_WhenLabeled`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`
- [x] An `id` given stays on the field's root, and its boxes get it with `-date` and `-time` after it. `TbDateTimePickerTests.Render_ShouldNameItsBoxesFromTheFieldsId_WhenGivenAnId`

## Testing helpers

- [x] A typed date in another month reports that month in `MonthChanged` before the commit counts, so Playwright's `ChooseAsync` and `EnterAsync` wait for the app's handler, as the date picker's do. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenACallbackComesApartFromTheChange`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- One box for both the date and the time: the date box reads the app's format and opens a calendar, and the time box reads the culture's form and opens a list of times.
