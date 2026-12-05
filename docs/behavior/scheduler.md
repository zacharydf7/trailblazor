# Scheduler

Pattern: [Grid](https://www.w3.org/WAI/ARIA/apg/patterns/grid/) as a layout grid, with time slots as rows and days as columns, or in the month view the [date picker dialog](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/examples/datepicker-dialog/)'s grid of days; each event is a [button](https://www.w3.org/WAI/ARIA/apg/patterns/button/) inside the cell where it starts; the agenda view is headings, each followed by a list of event buttons, and follows no grid pattern

Familiar apps: Google Calendar's day, week, month and schedule views, Outlook's calendar, Apple Calendar

## Keyboard

- [x] Tab reaches the grid at one slot, the one focus last left or, the first time, the first slot of the working day on the shown date; Tab again leaves the grid. `TbSchedulerTests.Render_ShouldGiveTheTabStopToTheWorkingDaysFirstSlotOnTheDate_WhenFocusHasntBeenInside`, `SchedulerTests.Keys_ShouldMoveBetweenSlotsDaysAndTheAllDayRow_WhenArrowsHomeAndEndArePressed`, `SchedulerTests.Keys_ShouldShowTheNextPeriodAndKeepFocusOnTheSlot_WhenTheyMovePastTheDaysShown`
- [x] Up and Down move to the slot before or after in the same day, and to the all-day cell above the first slot. `SchedulerTests.Keys_ShouldMoveBetweenSlotsDaysAndTheAllDayRow_WhenArrowsHomeAndEndArePressed`
- [x] Left and Right move to the same slot on the day before or after, and past the first or last day shown to the period before or after; in right-to-left text they swap. `SchedulerTests.Keys_ShouldMoveBetweenSlotsDaysAndTheAllDayRow_WhenArrowsHomeAndEndArePressed`, `SchedulerTests.Keys_ShouldShowTheNextPeriodAndKeepFocusOnTheSlot_WhenTheyMovePastTheDaysShown`, `SchedulerTests.Keys_ShouldSwapLeftAndRight_WhenTheTextRunsRightToLeft`, `TbSchedulerTests.ShowDate_ShouldShowThePeriodWithTheDate_WhenTheKeysMovePastTheShownDays`
- [x] Home and End move to the day's first and last slot, and Ctrl+Home and Ctrl+End to the working day's first and last slot. `SchedulerTests.Keys_ShouldMoveBetweenSlotsDaysAndTheAllDayRow_WhenArrowsHomeAndEndArePressed`
- [x] Page Up and Page Down show the period before or after and keep focus on the same slot of the same weekday. `SchedulerTests.Keys_ShouldShowTheNextPeriodAndKeepFocusOnTheSlot_WhenTheyMovePastTheDaysShown`
- [x] Shift with Up or Down widens a range of slots from where it started, within one day. `SchedulerTests.Keys_ShouldSelectTheSlotsShiftChoseAndClearThem_WhenSpaceThenEscapeArePressed`
- [x] Space selects the focused slot, or the range Shift widened, and raises `OnSlotSelect`; Enter does the same on a slot with no events. `SchedulerTests.Keys_ShouldSelectTheSlotsShiftChoseAndClearThem_WhenSpaceThenEscapeArePressed`, `TbSchedulerTests.Select_ShouldRaiseOnSlotSelectWithTheSlotsInstants_WhenTheScriptSelectsSlots`
- [x] Enter on a slot that holds events moves focus to its first event; Up and Down move between that cell's events, and Escape goes back to the slot. `SchedulerTests.Keys_ShouldReachOpenMoveBetweenAndLeaveEvents_WhenEnterArrowsAndEscapeArePressed`
- [x] Enter or Space on an event raises `OnItemClick`. `SchedulerTests.Keys_ShouldReachOpenMoveBetweenAndLeaveEvents_WhenEnterArrowsAndEscapeArePressed`
- [x] Escape on a slot drops a range Shift widened. `SchedulerTests.Keys_ShouldSelectTheSlotsShiftChoseAndClearThem_WhenSpaceThenEscapeArePressed`
- [x] In the month view, Tab reaches the grid at the date shown; Left and Right move a day, swapped in right-to-left text, Up and Down a week, Home and End to the week's first and last day, Page Up and Page Down a month, and Shift with them a year. Page Up and Page Down show the other month even when the date already shows at the edge of this one. `TbSchedulerTests.Render_ShouldShowTheMonthsWeeksFromTheCulturesFirstDayWithTodayMarked_WhenTheViewIsMonth`, `SchedulerTests.MonthKeys_ShouldMoveByDayWeekAndMonth_WhenArrowsHomeEndAndPageKeysArePressed`
- [x] In the month view, Enter on a day moves to its first event, or to "+N more" when no bar starts there, Up and Down move between its events and its "+N more" button, and Enter or Space on "+N more" opens a popover listing all of the day's events, with focus on the first; Up and Down move through the list, Enter opens an event and closes the list, and Escape closes it and goes back to "+N more", where Escape goes back to the day. `SchedulerTests.MonthKeys_ShouldReachEveryEventOfADay_WhenEnterOpensItsPlusNMoreList`
- [x] In the month view, Space selects the day, as does Enter on a day with no events, and raises `OnSlotSelect` with the whole day as an all-day slot; Escape drops the selection. `TbSchedulerTests.Select_ShouldRaiseOnSlotSelectWithTheWholeDay_WhenTheScriptSelectsAMonthsDay`, `SchedulerTests.MonthKeys_ShouldSelectADayAndClearIt_WhenSpaceEnterAndEscapeArePressed`
- [x] In the agenda view, Tab moves through the events, which keep the browser's own keys, and Enter or Space opens one. `SchedulerTests.Agenda_ShouldListTheWeekByDayAndOpenAnEvent_WhenTabbedThroughAndClicked`

## Pointer

- [x] A click on a slot selects it and raises `OnSlotSelect`; dragging up or down from a slot selects the slots it crosses in that day. `SchedulerPointerTests.Click_ShouldSelectOneSlotOrADay_WhenASlotOrAnAllDayCellIsClicked`, `SchedulerPointerTests.Drag_ShouldSelectTheSlotsCrossed_WhenTheMouseDragsDownADay`
- [x] A click on an all-day cell selects that day as an all-day slot. `SchedulerPointerTests.Click_ShouldSelectOneSlotOrADay_WhenASlotOrAnAllDayCellIsClicked`
- [x] In the month view, a click on a day selects it as an all-day slot, and a click on an event opens it, as does one in a "+N more" list. `SchedulerTests.MonthClick_ShouldSelectTheDayOrOpenTheEvent_WhenADayOrAnEventIsClicked`, `TbSchedulerTests.Driver_ShouldOpenAnEventFromPlusNMore_WhenItShowsOnlyInTheDaysList`
- [x] A click on an event raises `OnItemClick` and selects no slot. `SchedulerPointerTests.Click_ShouldOpenTheEventAndSelectNoSlot_WhenAnEventIsClicked`, `TbSchedulerTests.Event_ShouldRaiseOnItemClick_WhenClicked`
- [x] The toolbar's Today, Previous and Next buttons show the period with today, the one before and the one after, and its view buttons switch between the views in `Views`. `TbSchedulerTests.Today_ShouldShowThePeriodWithToday_WhenPressed`, `TbSchedulerTests.Next_ShouldShowTheNextWeekAndReadItOut_WhenPressed`, `TbSchedulerTests.Driver_ShouldPressPreviousUntilTheDateShowsAndSwitchViews_WhenAskedTo`, `TbSchedulerTests.Views_ShouldSwitchTheView_WhenAViewButtonIsPressed`

## Touch

- [x] A tap on a slot selects it and a tap on an event opens it. `SchedulerTests.Tap_ShouldSelectASlotAndOpenAnEvent_WhenTapped`
- [ ] UNCONFIRMED: a drag across slots scrolls the grid rather than selecting a range, so a touch user selects one slot at a time. #332

## Focus

- [x] Each slot is a `gridcell` named by its content: hidden text with its day, its date, its times and how many events start in it, such as "Tuesday, March 10, 2026, 9:30 AM to 10:00 AM, 2 events", then those events. `TbSchedulerTests.Render_ShouldNameEachSlotByItsDayAndTimes_WhenGivenEventsThatStartInIt`
- [x] Each day's header is a `columnheader`, each slot's time a `rowheader`, and today's header has `aria-current="date"`. `TbSchedulerTests.Render_ShouldShowTheWeekFromTheCulturesFirstDayWithTodayMarked_WhenTheViewIsWeek`
- [x] An event is named by its title and its time in words; an all-day event says "all day", a templated event adds its times as hidden text, and a time in an hour the clocks repeat carries the zone's name. `TbSchedulerTests.Render_ShouldPutAnEventInTheCellWhereItStartsStretchedOverItsLength_WhenGivenATimedEvent`, `TbSchedulerTests.Render_ShouldLayAnAllDayEventAcrossTheDatesItGivesAsWritten_WhenItLastsAllDay`, `TbSchedulerTests.Render_ShouldSetTheRepeatedHoursEventsSideBySideWithTheirZones_WhenTheClocksGoBack`, `TbSchedulerTests.Render_ShouldNameATemplatedEventByWhatItShowsAndItsHiddenTimes_WhenGivenAnItemTemplate`
- [x] A slot in the hour the clocks skip is shaded and named "no such time". `TbSchedulerTests.Render_ShouldShadeAndNameTheSlotsOfTheSkippedHour_WhenTheClocksGoForward`
- [x] Moving to another period reads its title out once, politely, and the slot focus was on stays focused in the new period. `TbSchedulerTests.Next_ShouldShowTheNextWeekAndReadItOut_WhenPressed`, `SchedulerTests.Keys_ShouldShowTheNextPeriodAndKeepFocusOnTheSlot_WhenTheyMovePastTheDaysShown`
- [x] In the month view, the grid is named by the month, its column headers by the weekdays' full names, and each day is a `gridcell` named by its date and how many events it has, such as "Tuesday, June 16, 2026, 5 events"; today's has `aria-current="date"`. `TbSchedulerTests.Render_ShouldShowTheMonthsWeeksFromTheCulturesFirstDayWithTodayMarked_WhenTheViewIsMonth`, `TbSchedulerTests.Render_ShouldListEveryEventOfADayBehindPlusNMore_WhenItHasMoreThanTheRowsShow`
- [x] In the month view, an event over several days is a bar across them in the first lane free all that way, carried on into the next week as a second bar; a timed event that starts and ends on the same date shows its start, and its name holds its times. `TbSchedulerTests.Render_ShouldStackEachWeeksBarsInLanes_WhenTheMonthHasEventsOverSeveralDays`
- [x] A month day with more events than `MonthEventRows` ends with a "+N more" button counting those that don't show; its popover is named by the date and lists all of the day's events. `TbSchedulerTests.Render_ShouldListEveryEventOfADayBehindPlusNMore_WhenItHasMoreThanTheRowsShow`
- [x] Moving to another month reads the month out. `TbSchedulerTests.Next_ShouldShowTheNextMonthAndReadItOut_WhenPressedInTheMonthView`
- [x] The agenda view is a `group` named by its seven days. Each day that has events gets a heading at `AgendaHeadingLevel` holding its full date, with `aria-current="date"` on today's, followed by a list of the day's events: all-day events first, then by start, each a button named by its text and times. An event over several days is listed on each. A week without events says "No events". `TbSchedulerTests.Render_ShouldListEachDaysEventsUnderItsHeading_WhenTheViewIsAgenda`, `TbSchedulerTests.Render_ShouldWriteTheDayHeadingsAtTheLevelGiven_WhenAgendaHeadingLevelIsSet`, `TbSchedulerTests.Render_ShouldSayThereAreNoEvents_WhenTheAgendasPeriodHasNone`
- [x] Moving to another week of the agenda reads its days out. `TbSchedulerTests.Next_ShouldShowTheNextSevenDaysAndReadThemOut_WhenPressedInTheAgendaView`
- [x] A selected range of slots has `aria-selected="true"` on its cells. `SchedulerTests.Keys_ShouldSelectTheSlotsShiftChoseAndClearThem_WhenSpaceThenEscapeArePressed`

## Reflow and print

- [x] When `Views` includes the agenda, a week, work week or month too narrow to show its days without scrolling sideways, as at 320 pixels wide, shows a "Show as a list" button that switches to the agenda and moves focus into it (WCAG 1.4.10). `SchedulerTests.Narrow_ShouldOfferTheAgendaAndMoveFocusIntoIt_WhenAViewIsTooNarrowForItsDays`, `TbSchedulerTests.ShowAgenda_ShouldSwitchToTheAgenda_WhenPressedInTheWeekView`, `TbSchedulerTests.ShowAgenda_ShouldBeOffered_WhenGivenAViewOfDays`
- [x] Printed, the scheduler drops its scroll box and its toolbar except the title; a day or week keeps the working day, widened to the period's events, a month its weeks and the agenda its whole list. `SchedulerTests.Print_ShouldDropTheScrollAndButtonsAndKeepTheWorkingDay_WhenPrinted`, `TbSchedulerTests.Render_ShouldLeaveOutOfPrintTheSlotsBeyondTheWorkingDayAndItsEvents_WhenAWeekHasEventsOutsideIt`

## Styles

Nothing of its own: its styles are in `trailblazor.css`.

## Not applicable

- Moving and resizing events, by drag, keys or "Change time…", in the time grid and the month view: #832.
- Resources (#833) and repeating events (#834, #835).
- Printing the resource timeline view (#833), which its first version leaves out.
- A built-in form for an event's details: the app owns its fields and validation, as with the Kanban board, and the docs show a `TbDialog` opened from `OnSlotSelect` and `OnItemClick`.
- Importing or exporting .ics files: an app can use any feed library.
- Showing an event's whole text in the grid: an accepted gap. The event's box is sized by its times, as in other calendars, so a long title is cut off with an ellipsis, and wider text spacing (WCAG 1.4.12) can cut off a title that fit before. The event's button is still named by its whole title, and the app shows the whole title in what `OnItemClick` opens. The agenda view shows whole titles. `TextSpacingTests` leaves the event's text out.
