# Date range picker

Pattern: [Date picker dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/examples/datepicker-dialog/)

Familiar apps: the date ranges on flight and hotel booking sites, Google Analytics

## Keyboard

- [x] Enter or Space on the calendar button opens the calendar, since it's a native popover button. `TbDateRangePicker.razor`
- [x] An Enter held on the calendar button opens the calendar without picking a day, and one held on a month's title, or on a month of the year it shows, changes the view once. `DialogHeldEnterTests.DateRangePicker_ShouldOpenAndPickNothing_WhenEnterIsHeldOnItsCalendarButton`, `DateRangePickerTests.Title_ShouldChangeTheViewOnceAndPickNothing_WhenEnterIsHeld`
- [x] An Enter held on a day picks the range's start and leaves the end to another press. `DateRangePickerTests.Calendar_ShouldPickOnlyTheStart_WhenEnterIsHeldOnADay`
- [x] Left and Right move by a day, and Up and Down by a week. `DateRangePickerTests.Calendar_ShouldMoveByDayWeekAndMonthAndShowNewMonths_WhenKeysArePressed`
- [x] Left and Right follow the reading direction. `DateRangePickerTests.Calendar_ShouldMoveToTheNextDayWithTheLeftArrow_WhenThePageIsRightToLeft`
- [x] Home and End go to the start and end of the week. `DateRangePickerTests.Calendar_ShouldMoveByDayWeekAndMonthAndShowNewMonths_WhenKeysArePressed`
- [x] Page Up and Page Down change the month, and with Shift the year, bringing it into view. `DateRangePickerTests.Calendar_ShouldMoveByDayWeekAndMonthAndShowNewMonths_WhenKeysArePressed`
- [x] Keys pressed faster than the server shows each month still land on the day they move to, and Enter or Space then picks that day, even with more keys pressed before it shows. `DateRangePickerTests.Calendar_ShouldLandOnTheDayTheKeysMovedTo_WhenTheyRunAheadOfTheServer`, `DateRangePickerTests.Calendar_ShouldPickTheDayTheKeysMovedTo_WhenEnterOrSpaceRunsAheadOfTheServer`, `DateRangePickerTests.Calendar_ShouldPickTheDayAndKeepMoving_WhenAnArrowFollowsAnEnterThatRanAheadOfTheServer`
- [x] Alt, Ctrl or Cmd with these keys stays with the browser, so Alt+Left still goes back. `DateRangePickerTests.Calendar_ShouldLeaveTheKeysToTheBrowser_WhenAltCtrlOrCmdIsHeld`
- [x] Enter or Space picks the day, since each day is a button. `TbDateRangePicker.razor`
- [x] Escape closes the calendar, keeps the range and returns focus to the button. `DateRangePickerTests.Calendar_ShouldCloseAndKeepTheRange_WhenEscapeIsPressed`
- [x] Typed dates commit when both read in order, on Enter or on leaving the box. `DateRangePickerTests.Typing_ShouldCommitBothDates_WhenTheyReadInOrder`
- [x] A typed date may leave out leading zeros. `TbDateRangePickerTests.Change_ShouldReadTheStart_WhenItLeavesOutLeadingZeros`
- [x] Dates can be typed in any script's digits, with or without the direction marks that Arabic dates have. `TypedTextTests.TryReadDate_ShouldReadTheShownDateAndTheSameTypedPlainly_WhenGivenEveryCulture`
- [x] While the end is being chosen, moving focus with the keys previews the range, as the pointer does. `DateRangePickerTests.Calendar_ShouldPreviewTheRange_WhenTheKeysMoveFocusToALaterDay`, `DateRangePickerTests.Calendar_ShouldPreviewTheWholeRange_WhenPagingKeepsFocusOnTheSameButton`, `DateRangePickerTests.Calendar_ShouldPreviewTheRange_WhenAnArrowFollowsEnterBeforeTheServerAnswers`

## Pointer

- [x] Clicking around the date boxes, such as on the field's padding, focuses the start box, unless it lands on a button. `FieldBoxTests.Box_ShouldFocusItsFirstInput_WhenItHoldsTwo`
- [x] A press in the open calendar leaves it open and doesn't move focus to the start box. `FieldBoxTests.Box_ShouldLeaveItsPanelOpenAndItsInputUnfocused_WhenThePanelIsPressed`
- [x] The first click starts the range, and the second ends it, commits once and closes. `TbDateRangePickerTests.Pick_ShouldRaiseTheRangeOnce_WhenTheEndIsPicked`
- [x] After a click that doesn't focus the day, as in Safari on a Mac, the keys still move from the picked day, and a click on a month button leaves focus where it was. `DateRangePickerTests.Calendar_ShouldMoveOnFromThePickedDay_WhenAClickLeavesFocusOnThePage`, `DateRangePickerTests.Calendar_ShouldKeepOneTabStop_WhenAMonthButtonClickLeavesFocusOnThePage`
- [x] A second click on an earlier day starts over from that day. `TbDateRangePickerTests.Pick_ShouldStartAgain_WhenTheSecondDayIsEarlier`
- [x] A second click on the same day makes a one-day range, unless `MinDays` is more than 1, when the click does nothing. `TbDateRangePicker.cs`, `TbDateRangePickerTests.Pick_ShouldOfferOnlyEndsThatFitTheLength_WhenMinDaysAndMaxDaysAreSet`
- [x] A day that can't be chosen ignores the click. `TbDateRangePickerTests.Pick_ShouldIgnoreTheDay_WhenItCantBeChosen`
- [x] Hovering a later day previews the range. `DateRangePickerTests.Calendar_ShouldPreviewTheRange_WhenThePointerRestsOnALaterDay`
- [x] Closing mid-range drops the start and the preview. `DateRangePickerTests.Calendar_ShouldDropThePreview_WhenClosedAndOpenedAgain`
- [x] The month buttons page the calendar and leave a day in the tab order. `TbDateRangePickerTests.PreviousMonth_ShouldKeepADayInTheTabOrder_WhenPagingPastTheEarliestDate`
- [x] The two months stop at January of year 1 and December 9999, the first and last months a date can have, and the month button that would go past them turns off. `TbDateRangePickerTests.Calendar_ShouldStopAtTheLastMonthADateCanHave_WhenTheRangeStartsInDecember9999`, `TbDateRangePickerTests.Calendar_ShouldStopAtTheFirstMonthADateCanHave_WhenTheRangeStartsInYear1`
- [x] The keys stop at the first day of year 1 and the last day of 9999. `DateRangePickerTests.Calendar_ShouldStayAtTheLastDayADateCanHave_WhenAKeyMovesPastIt`
- [x] A month's title is a button that shows its year's months in place of the two months, and then the decade's years. The month picked takes the place of the one whose title was pressed, a start already picked is kept, and only months `Min` and `Max` allow can be picked. Closing goes back to the days. `DateRangePickerTests.Title_ShouldReachAMonthTwoYearsBackInFourTaps_WhenTheScreenIsAPhone`, `TbDateRangePickerTests.Title_ShouldPutThePickedMonthInItsPlace_WhenTheMonthIsYearsAway`, `TbDateRangePickerTests.Title_ShouldKeepTheFirstDayPicked_WhenTheLastDaysMonthIsPickedFromTheYear`, `TbDateRangePickerTests.Title_ShouldOfferOnlyTheMonthsThatCanBeChosen_WhenMinAndMaxAreSet`, `TbDateRangePickerTests.Title_ShouldShowTheTwoMonthsAgain_WhenThePickerClosesOnTheYear`
- [x] A preset commits its range and closes. One that can't be chosen, such as one that ends after `Max`, shows a message too. `DateRangePickerTests.Preset_ShouldCommitItsRangeAndClose_WhenChosen`, `TbDateRangePickerTests.Preset_ShouldShowAMessage_WhenItsRangeCantBeChosen`
- [x] A range the user couldn't choose shows a message and stops the form when the app sets it or a static form posts it, unless the field is disabled or read-only: an end that can't be chosen, an end before the start, or a length outside `MinDays` and `MaxDays`. `TbDateRangePickerTests.Submit_ShouldRefuseARangeThatCantBeChosen_WhenTheAppSetIt`, `DateRangePickerTests.Post_ShouldBeRefusedWithAMessage_WhenAStaticFormPostsARangeThatIsTooLong`, `TbFormTests.Submit_ShouldAllowANumberPastItsLimit_WhenTheFieldIsDisabledOrReadOnly`
- [x] Clicking elsewhere or the calendar button again closes without changing the range, rather than reopening. `DateRangePickerTests.Calendar_ShouldCloseAndKeepTheRange_WhenItsButtonIsClickedAgain`, `DateRangePickerTests.Calendar_ShouldCloseAndKeepTheRange_WhenClickedOutside`, `DateRangePickerTests.Calendar_ShouldCloseAndKeepTheRange_WhenItsButtonIsTappedAgain`
- [x] In forced-colors mode, today is underlined, since every day's border takes the text color, and is struck through as well when it can't be chosen. `DateRangePickerTests.Today_ShouldBeUnderlined_WhenColorsAreForced`, `DateRangePickerTests.Today_ShouldBeUnderlinedAndStruckThrough_WhenItCantBeChosenAndColorsAreForced`

## Touch

- [ ] A tap on the field's padding focuses the start box. UNCONFIRMED
- [x] A tap picks a day through the same click handler. `date-range-picker.js`
- [x] A press that turns into a scroll leaves no range preview drawn. `DateRangePickerTests.Calendar_ShouldDropThePreview_WhenAPressBecomesAScroll`
- [x] On a narrow screen the months wrap, and the panel stays within the screen and scrolls. `trailblazor.css`
- [x] In a window under 760px wide, the presets sit in a row above the calendar and wrap. `trailblazor.css`
- [x] When only one month fits across, the months stack in the middle of the panel, with the previous and next buttons on either side of the first month's title. `DateRangePickerTests.Calendar_ShouldCenterItsMonthsBetweenTheirButtons_WhenOneOrTwoFitAcross`

## Focus

- [x] `@bind-Open` opens and closes the calendar from code and reports the user closing it. Only a new value from the parent opens or closes it. `PickersOpenTests.Picker_ShouldOpenFromCodeAndReportAClose_WhenItsOpenIsBound`
- [x] Opening puts focus on the range's start, or today, or the nearest allowed day. `DateRangePickerTests.Calendar_ShouldOpenOnTheStartAndCommitTheRange_WhenTwoDaysArePicked`
- [x] Focus moves to the year's months as a title shows them, and back to a day once one is picked. Escape there closes the calendar and returns focus to its button. `DateRangePickerTests.Title_ShouldKeepFocusInTheCalendar_WhenTheKeysPickAMonthOrEscape`
- [x] A calendar clicked open before its script has loaded is placed and takes focus once it has, and an opening reported twice doesn't move focus a second time. `DateRangePickerTests.Calendar_ShouldPlaceItselfAndTakeFocus_WhenOpenedBeforeItsScriptHasLoaded`, `DateRangePickerTests.Calendar_ShouldLeaveFocusWhereItIs_WhenAnOpeningIsReportedTwice`
- [x] Only one day is in the tab order, across both months. `TbDateRangePickerTests.Render_ShouldPutOneDayInTheTabOrder_WhenTwoMonthsShow`
- [x] A day that can't be chosen can still take focus. `TbDateRangePicker.razor`
- [x] Committing a range returns focus to the calendar button. `DateRangePickerTests.Calendar_ShouldOpenOnTheStartAndCommitTheRange_WhenTwoDaysArePicked`
- [x] A calendar that closes with the focus inside it gives the focus to its button as it starts to close, before the browser hides it. A calendar opened from code gives it to its button too, not to what had the focus as it opened. A control that takes the focus after that keeps it. `DateRangePickerTests.Calendar_ShouldLeaveFocusWhereItWent_WhenAnotherControlTakesItBeforeTheCalendarHearsItClosed`, `DateRangePickerTests.Calendar_ShouldCloseAndKeepTheRange_WhenEscapeIsPressed`, `PickersOpenTests.Picker_ShouldGiveFocusToItsButton_WhenItWasOpenedFromCodeAndEscapeClosesIt`
- [x] After a range is picked the calendar button has the focus again, with a focus ring only if the keyboard picked, in WebKit on Linux too. `DateRangePickerTests.Calendar_ShouldRingItsButtonOnlyForTheKeyboard_WhenARangeIsPicked`
- [x] A calendar that closes and opens again before the browser has reported either, as two calls from code in one task do, takes focus on its day again. `DateRangePickerTests.Calendar_ShouldTakeFocusAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither`
- [x] Tabbing out of the calendar closes it, including Shift+Tab back to the calendar button. `DateRangePickerTests.Calendar_ShouldClose_WhenShiftTabMovesFocusBackToItsButton`
- [x] Clearing moves focus to the start box. `DateRangePickerTests.Clear_ShouldEmptyBothDatesAndFocusTheStart_WhenClicked`
- [x] A read-only field keeps its boxes read only and turns off its buttons. `TbDateRangePickerTests.Render_ShouldTurnOffItsButtonsAndLeaveOutClear_WhenReadOnlyAndClearable`
- [x] A click on a blank part of the calendar, such as beside a month's title, leaves focus where it was, so the keys still work and Escape returns focus to the calendar button. `DateRangePickerTests.Calendar_ShouldKeepItsKeys_WhenABlankPartIsPressed`
- [x] `Start` and `End` content sit in the box before the start box and after the end box, with `End` before the field's own buttons, on a static page too. `FieldAdornmentTests.Render_ShouldPutTheAppsStartAndEndFirstInTheBoxsSlots_WhenGivenStartAndEnd`
- [x] With `MinDays` and `MaxDays`, once the start is picked the ends outside the length are unavailable and the rule is read out with the prompt for the end, and a typed range outside it gets a message saying which limit it breaks. `TbDateRangePickerTests.Pick_ShouldOfferOnlyEndsThatFitTheLength_WhenMinDaysAndMaxDaysAreSet`, `TbDateRangePickerTests.Change_ShouldSayTheRangeIsTooShortOrLong_WhenTypedOutsideTheLength`, `TbDateRangePickerTests.MinDays_ShouldSayOneDay_WhenTheLimitIsOne`, `TbDateRangePickerTests.Render_ShouldThrow_WhenTheLengthLimitsCantBeMet`
- [x] `FirstDayOfWeek` starts each month's weeks on that day in place of the culture's. `TbDateRangePickerTests.FirstDayOfWeek_ShouldStartEachWeekOnIt_WhenSet`
- [x] `DayTemplate` adds content under each day, which describes the day and leaves its name and its disabled and selected states as they were; it sits under the number, and on a day that can't be chosen only the number is struck through. `TbDateRangePickerTests.DayTemplate_ShouldShowUnderTheDayAndKeepItsNameAndState_WhenGiven`, `DateRangePickerTests.DayTemplate_ShouldShowItsContentUnderTheNumberInsideTheDay_WhenGiven`
- [x] An empty field's calendar opens its first month on `DefaultMonth`, or today's month without one, or on the nearest month `Min` and `Max` allow when they rule that out, and shows it again after a clear. `TbDateRangePickerTests.DefaultMonth_ShouldShowOnlyWhileTheFieldIsEmpty_WhenTheRangeIsCleared`, `TbDateRangePickerTests.DefaultMonth_ShouldGiveWayToTheNearestAllowedMonth_WhenMinRulesItOut`, `TbDateRangePickerTests.MonthChanged_ShouldReportTodaysMonth_WhenTheRangeIsCleared`
- [x] `MonthChanged` reports the first of the two months shown once the page is interactive, and again whenever the month buttons or keys page or closing, typing or clearing shows other months; a static page reports none. The app's handler holds up neither the month buttons, nor focus after a clear, nor `OpenChanged`. `TbDateRangePickerTests.MonthChanged_ShouldReportTheFirstMonthShown_WhenTheCalendarPagesAndCloses`, `TbDateRangePickerTests.MonthChanged_ShouldReportTheTypedRangesMonth_WhenARangeIsTypedWhileClosed`, `TbDateRangePickerTests.MonthChanged_ShouldReportTodaysMonth_WhenTheRangeIsCleared`, `TbDateRangePickerTests.MonthChanged_ShouldNotBeRaised_WhenStatic`, `TbDateRangePickerTests.NextMonth_ShouldPageOnEachPress_WhenMonthChangedIsStillRunning`, `TbDateRangePickerTests.MonthChanged_ShouldNotHoldUpFocusOrOpenChanged_WhenTheAppsHandlerIsStillRunning`
- [x] With `ShowWeekNumbers`, each month's weeks are numbered by the culture's rule, as on the calendar. `TbDateRangePickerTests.ShowWeekNumbers_ShouldNumberEachMonthsWeeks_WhenSet`
- [x] In forced colors, the range's days, its first and last included, take the system's highlight colors. `DateRangePickerTests.Range_ShouldTakeTheHighlight_WhenColorsAreForced`
- [x] The days between the start and the end say "in range" in their names, as the ends say which end they are. `TbDateRangePickerTests.Render_ShouldSayWhichEndOfTheRangeADayIsOrThatItsInIt_WhenGivenARange`
- [x] A bad start and a bad end show as two messages, each describing its own box, and a typed end before the start describes only the end box; any other message, such as one about a range the app set, or from `Validation` or an `Error`, describes both boxes, as do two messages that read the same. A failed submit still focuses the first bad box. `TbDateRangePickerTests.Change_ShouldGiveEachBoxItsOwnMessage_WhenNeitherCanBeRead`, `TbDateRangePickerTests.Change_ShouldMarkTheEnd_WhenItComesBeforeTheStart`, `TbDateRangePickerTests.Change_ShouldDescribeBothBoxesByTheWholeError_WhenOnlyTheFieldsValidationFails`, `TbDateRangePickerTests.Change_ShouldDescribeBothBoxesByTheWholeError_WhenBothBoxesHaveTheSameMessage`, `DateRangePickerTests.Typing_ShouldGiveEachBoxItsOwnMessage_WhenNeitherDateCanBeRead`, `FormTests.Form_ShouldFocusTheStartBox_WhenASubmitFailsOnTwoDatesThatCantBeRead`
- [x] The calendar button is described by the field's label, as the clear button is. `TbDateRangePickerTests.Render_ShouldDescribeTheCalendarButtonByTheFieldsLabel_WhenLabeled`
- [x] An `id` given stays on the field's root, and its boxes get it with `-start` and `-end` after it. `TbDateRangePickerTests.Render_ShouldNameItsBoxesFromTheFieldsId_WhenGivenAnId`
- [x] The panel fades in, and in Chrome and Edge fades out, inert and hidden from screen readers, once closed; with reduced motion it opens and closes at once. `trailblazor.css`

## Testing helpers

- [x] A typed range that starts in another month reports that month in `MonthChanged` before the commit counts, so Playwright's `ChooseAsync` and `EnterAsync` wait for the app's handler. `HelperWaitTests.Helpers_ShouldReturnOnceTheAppHasRunItsCallback_WhenACallbackComesApartFromTheChange`

## Telemetry

- [x] With a `TelemetryName`, each new value the user commits counts one `change` in `trailblazor.control.used`, never the value; a value the app sets, a form reset or a smart paste counts nothing. A range picked in the calendar counts once, when its end is picked. `TelemetryUseContractTests.TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent`, and for the field base's rule `FieldTelemetryTests.TextField_ShouldCountNothing_WhenTheAppSetsTheValue`, `FieldTelemetryTests.TextField_ShouldCountNothingForAFormResetAndCountTypingAfterIt_WhenTheResetCutTypingShort`, `FieldTelemetryTests.TextField_ShouldCountNothing_WhenASmartPasteFillsIt`, `FieldTelemetryTests.DateRangePicker_ShouldCountOnce_WhenTheEndOfARangeIsPicked`

## Not applicable

- Tab staying inside the calendar, as in the pattern's modal: it's a popover, and tabbing out closes it so it doesn't cover what's next.
- Opening when a box is clicked or focused: the boxes are for typing, and the button opens the calendar, as in the pattern.
- A second click on an earlier day swapping the ends: it starts a new range from that day.
