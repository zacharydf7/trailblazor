# Date picker

Pattern: [Date picker dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/examples/datepicker-dialog/), with a box to type the date

Familiar apps: the date field of a booking or travel form, a due-date field in a task app

## Keyboard

- [x] Typing a date in the field's format and leaving the box sets it; text it can't read, or a date that can't be chosen, shows a message and keeps the date. `TbDatePickerTests.Change_ShouldSetTheDate_WhenTheTextIsInTheFormat`, `TbDatePickerTests.Change_ShouldShowAMessageAndKeepTheDate_WhenTheTextCantBeRead`, `TbDatePickerTests.Change_ShouldRefuseTheDate_WhenItCantBeChosen`
- [x] A date may also come as 1990-05-04, which is how a browser fills in a birthday when the app sets `autocomplete="bday"`. `TbDatePickerTests.Change_ShouldReadTheDate_WhenItIsWrittenAsABrowserFillsItIn`, `AutofillTests.Field_ShouldGiveItsInputTheAppsAutocomplete_WhenTheAppSetsOne`
- [x] A typed date may leave out leading zeros or give the year in two digits, and the format hint uses the localizer's letters. `TbDatePickerTests.Change_ShouldReadTheDate_WhenItLeavesOutLeadingZerosOrTwoYearDigits`, `LocalizationTests.DatePicker_ShouldWriteItsFormatHintInTheLocalizersLetters_WhenTheyAreTranslated`
- [x] A date can be typed in any script's digits, and in every culture as the box shows it, with or without the invisible direction marks that Arabic dates have. `TbDatePickerTests.Change_ShouldReadTheDate_WhenTypedInTheCulturesOrderWithAnyDigits`, `TypedTextTests.TryReadDate_ShouldReadTheShownDateAndTheSameTypedPlainly_WhenGivenEveryCulture`
- [x] Enter or Space on the calendar button opens the calendar with focus on the chosen date, or today, each time. `DatePickerTests.Picker_ShouldOpenOnTheChosenDayAndPickWithTheKeys_WhenTheCalendarButtonIsPressed`, `DatePickerTests.Picker_ShouldCloseKeepingTheDateAndReopenOnIt_WhenEscapeIsPressed`
- [x] The arrows, Home, End, Page Up and Page Down move as in a calendar, and Enter or Space picks the day, even the chosen one, closes the calendar and returns focus to the button. `DatePickerTests.Picker_ShouldOpenOnTheChosenDayAndPickWithTheKeys_WhenTheCalendarButtonIsPressed`, `DatePickerTests.Picker_ShouldCloseKeepingTheDateAndReopenOnIt_WhenEscapeIsPressed`
- [x] Escape closes the calendar without changing the date. `DatePickerTests.Picker_ShouldCloseKeepingTheDateAndReopenOnIt_WhenEscapeIsPressed`
- [x] Typing the field's current date in another form, such as "1/1/26", rewrites it in the field's format. `RefusedValuesTests.Fill_ShouldShowTheFieldsFormat_WhenTheSameDateOrTimeIsTypedAnotherWay`

## Pointer

- [x] Clicking a day in the calendar sets it; picking the chosen day again takes back a message about typed text. `TbDatePickerTests.Pick_ShouldSetTheDate_WhenADayIsClicked`, `TbDatePickerTests.Pick_ShouldTakeBackTheMessageAboutTypedText_WhenTheChosenDayIsPickedAgain`
- [x] The clear button clears the date and moves focus to the box. `TbDatePickerTests.Clear_ShouldClearTheDateAndFocusTheBox_WhenPressed`
- [x] A preset sets its date, closes the calendar and returns focus to the calendar button. With `Pick`, it sets the month or the year its date is in. One that can't be chosen is off. The next opening shows the chosen date, also when the calendar was on another month or showed a year's months. `TbDatePickerTests.ChoosePreset_ShouldShowTheChosenMonthNextTime_WhenTheCalendarWasMovedOrShowsMonths`, `DatePickerTests.ChoosePresetAsync_ShouldChooseItsDateAndClose_WhenThePresetIsOn`, `TbDatePickerTests.ChoosePreset_ShouldTakeItsDateAndCloseTheCalendar_WhenThePresetIsChosen`, `TbDatePickerTests.ChoosePreset_ShouldTurnOffAPreset_WhenItsDateCantBeChosen`, `TbDatePickerTests.ChoosePreset_ShouldTakeTheMonthItsDateIsIn_WhenThePickerPicksMonths`
- [x] The calendar opens 4px from the field's box, level with its start in either text direction, as a select's list does. `FieldSizeTests.Popup_ShouldOpenUnderTheFieldsBoxLevelWithItsStart_WhenOpened`

## Touch

- [x] Tapping the calendar button and a day does what clicking does. `TouchTests.DatePicker_ShouldTakeTheDay_WhenItsButtonAndADayAreTapped`

## Focus

- [x] The calendar isn't drawn until its button is first pointed at or focused, or it opens, so a closed field costs little. With a handler for `MonthChanged`, it's drawn with the page, so the app hears the first month then. `PopupContentTests.Popup_ShouldDrawItsCalendarOrTreeOnce_WhenItsButtonIsFirstFocused`, `PopupContentTests.Popup_ShouldDrawItsCalendarOrTree_WhenItsButtonIsPointedAt`, `PopupContentTests.Popup_ShouldDrawItsCalendarOrTree_WhenTheAppOpensIt`, `PopupContentTests.MonthChanged_ShouldRaiseTheFirstMonth_WhenTheCalendarHasntOpened`
- [x] On a slow link, a popup that opens before its calendar is drawn stays hidden until it is, then shows and takes focus; Escape or tabbing on in the meantime closes it for good, also when the Tab comes as the popup opens or goes past the page's last control. `SlowLinkTests.Popup_ShouldShowAndTakeKeysOnceItsContentIsDrawn_WhenItsButtonIsFirstUsed`, `SlowLinkTests.Popup_ShouldStayClosed_WhenEscapeClosesItBeforeItsContentIsDrawn`, `SlowLinkTests.Popup_ShouldCloseAndLeaveFocusAlone_WhenTheUserTabsOnBeforeItsContentIsDrawn`, `SlowLinkTests.Popup_ShouldCloseAndLeaveFocusAlone_WhenTheTabComesAsItOpens`, `SlowLinkTests.Popup_ShouldClose_WhenTabLeavesThePageBeforeItsContentIsDrawn`
- [x] A control outside the calendar that takes focus after the calendar starts to close keeps it, as with a popover. `popover.js`
- [x] After a day is picked the calendar button has the focus again, with a focus ring only if the keyboard picked, in WebKit on Linux too. `DatePickerTests.Picker_ShouldRingItsButtonOnlyForTheKeyboard_WhenADayIsPicked`
- [x] In the calendar, focus on the chosen date shows a ring in the day's text color inside its fill, which would hide the usual ring. `FocusRingTests.Ring_ShouldTakeTheTextsColorAndStayOnTheFill_WhenTheFocusedPartHasASolidFill`
- [x] `@bind-Open` opens and closes the calendar from code, and reports when it closes, whether the user dismisses it or picks a day. Only a new value from the parent opens or closes it. `PickersOpenTests.Picker_ShouldOpenFromCodeAndReportAClose_WhenItsOpenIsBound`, `TbDatePickerTests.Open_ShouldFollowOnlyANewValueFromTheParent_WhenTheUserClosesTheCalendar`, `TbDatePickerTests.Pick_ShouldCloseTheCalendarAndReportIt_WhenADayIsPicked`
- [x] When the app opens a calendar from code just as the user opens and closes it, the app's `Open` says whether the calendar ended up open. `SlowLinkTests.Popup_ShouldStayOpenOnThePageToo_WhenCodeOpensItAsTheUserOpensAndClosesIt`
- [x] A read-only picker can't be changed: the box can't be edited and the calendar button turns off. `TbDatePickerTests.Render_ShouldTurnOffTheBoxAndButton_WhenReadOnly`
- [x] The calendar's grid, not an autofocus mark, tells the popover where focus goes, so a field marked AutoFocus after the picker still takes focus as a dialog opens. `TbDatePickerTests.Render_ShouldMarkTheGridForThePopoverToFocus_WhenInteractive`
- [x] The box is named by the label and shows the format as its placeholder. `TbDatePickerTests.Render_ShouldShowTheDateInTheFormatWithItAsThePlaceholder_WhenGivenADate`
- [x] A date outside `Min` and `Max`, or one `IsDateDisabled` rules out, shows a message and stops the form when the app sets it or a static form posts it, unless the field is disabled or read-only. `TbDatePickerTests.Submit_ShouldRefuseADateThatCantBeChosen_WhenTheAppSetIt`, `DatePickerTests.Post_ShouldBeRefusedWithAMessage_WhenAStaticFormPostsADateThatCantBeChosen`, `TbFormTests.Submit_ShouldAllowANumberPastItsLimit_WhenTheFieldIsDisabledOrReadOnly`
- [x] A date that can't be chosen shows its message once, under the box and not in the calendar too. `TbDatePickerTests.Leave_ShouldLeaveTheMessageToThePicker_WhenItsCalendarIsLeft`
- [x] Before the page is interactive, the browser's own date box stands in and posts the date. `TbDatePickerTests.Render_ShouldShowTheBrowsersDateBox_WhenStatic`, `DatePickerTests.ChooseAsync_ShouldPostTheDate_WhenThePickerIsStatic`
- [x] `Start` and `End` content sit in the box before and after the input, with `End` before the field's own buttons, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] `ShowWeekNumbers` numbers the calendar's weeks, as on the calendar. `TbDatePickerTests.ShowWeekNumbers_ShouldShowThemInTheCalendar_WhenSet`
- [x] `FirstDayOfWeek` starts the calendar's weeks on that day in place of the culture's. `TbDatePickerTests.FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet`
- [x] `DayTemplate` adds content under each day of the calendar, which describes the day and leaves its name and its disabled and selected states as they were. `TbDatePickerTests.DayTemplate_ShouldShowUnderTheDayAndKeepItsNameAndState_WhenGiven`
- [x] An empty field's calendar opens on `DefaultMonth`, or today's month without one, or on the nearest month `Min` and `Max` allow when they rule that out, and shows it again after closing or a clear. `TbDatePickerTests.Calendar_ShouldOpenOnTheNearestAllowedOrDefaultMonth_WhenTheFieldIsEmpty`, `TbDatePickerTests.DefaultMonth_ShouldShowAgainOnlyWhileTheFieldIsEmpty_WhenTheCalendarClosesOrTheDateIsCleared`, `TbDatePickerTests.Clear_ShouldShowTheDefaultMonthOrTodays_WhenTheFieldStartedWithADate`, `TbDatePickerTests.Calendar_ShouldShowTodaysMonthAgain_WhenTheAppTakesTheDateAway`
- [x] `MonthChanged` reports each month the calendar shows, once the page is interactive, as it pages and as closing shows the chosen month again. `TbDatePickerTests.MonthChanged_ShouldReportEachMonthShown_WhenTheCalendarPagesAndCloses`
- [x] With `Pick`, the box reads a month in the culture's short date without its day, or a year alone, and refuses one wholly outside `Min` and `Max`; its calendar opens on the months and a month picked there shows in the box. `TbDatePickerTests.Pick_ShouldReadAMonthOrAYearInTheCulturesFormat_WhenTyped`, `TbDatePickerTests.Pick_ShouldRefuseAMonthBeforeMin_WhenTyped`, `TbDatePickerTests.Pick_ShouldRefuseAYearAfterMax_WhenTyped`, `TbDatePickerTests.Pick_ShouldShowAMonthPickedInTheCalendarInTheBox_WhenItIsMonth`, `DatePickerTests.ChooseAsync_ShouldTypeTheMonth_WhenThePickerPicksMonths`
- [x] In forced colors, the calendar has a border on every side, which sets it off from the page. `ForcedColorsTests.Popup_ShouldHaveABorderOnEverySide_WhenColorsAreForced`
- [x] In forced colors, the chosen day takes the system's highlight, as in the calendar it shows. `CalendarTests.Calendar_ShouldDrawTheChosenDayInTheSystemHighlight_WhenColorsAreForced`
- [x] The chosen day, or month or year with `Pick`, in its calendar says "selected" in its name. `TbCalendarTests.TbCalendar_ShouldSayTheDayIsSelected_WhenItIsTheValue`, `DatePickerTests.Picker_ShouldOpenOnTheChosenDayAndPickWithTheKeys_WhenTheCalendarButtonIsPressed`
- [x] The calendar button is described by the field's label, so several pickers' buttons can be told apart. `TbDatePickerTests.Render_ShouldDescribeTheCalendarButtonByTheFieldsLabel_WhenLabeled`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`

## Testing helpers

- [x] `OpenAsync` and `CloseAsync` open and close the calendar in both packages, raising `OpenChanged`, and `IsOpen` (`IsOpenAsync` in Playwright) reads whether it's open. `OpenAsync` throws for a read-only, disabled or static field. In Playwright, `OpenAsync` also waits until the calendar takes keys, and both wait until the app's `OpenChanged` has finished. `PopupContentTests.DatePickerDrivers_ShouldOpenAndCloseTheCalendar_WhenAsked`, `PopupContentTests.DatePickerDrivers_ShouldRefuseToOpen_WhenTheFieldIsReadOnlyOrStatic`, `DriverReadsTests.OpenAsync_ShouldShowTheCalendarReadyForKeysUntilClosed_WhenADateFieldOpens`, `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenAPopupsOpenChangedIsSlow`
- [x] A typed date in another month reports that month in `MonthChanged` before the commit counts, so Playwright's `ChooseAsync` and `EnterAsync` wait for the app's handler. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenACallbackComesApartFromTheChange`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. A typed date counts when the box is left or Enter is pressed, and each pick counts. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`

## Not applicable

- Choosing a range: use a date range picker.
- A time of day: the date picker chooses dates; a newly picked or typed date is midnight.
