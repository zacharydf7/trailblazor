# Timeline

Pattern: none; a list of events, with nothing to operate

Familiar apps: the tracking history of a parcel, and the activity feed of an issue tracker

## Keyboard

A column timeline takes no focus; links or buttons in an event's content keep their own keys.

- [x] A row timeline is a tab stop, and Left and Right scroll it when it's wider than its box. `TimelineTests.RowTimeline_ShouldLineUpItsDotsAndScrollSideways_WhenNarrowerThanItsEvents`, `TbTimelineTests.Render_ShouldMarkTheListWithItsPositionAndRow_WhenGivenAPositionAndRow`

## Pointer

- [x] A line joins each event's dot to the next, and ends at the last event. `TimelineTests.Timeline_ShouldJoinEachDotToTheNextAndEndAtTheLast_WhenRendered`
- [x] An event shows its time in the current culture, its title, its content, and a dot in its tone or with its icon. `TbTimelineTests.Render_ShouldShowTheTimeInTheCurrentCultureForPeopleAndInIsoForMachines_WhenGivenATime`, `TbTimelineTests.Render_ShouldColorTheDotAndShowItsIcon_WhenGivenAToneAndAnIcon`
- [x] In forced-colors mode, the dots and the line keep the system's text color. `TimelineTests.Timeline_ShouldKeepItsDotsAndLine_WhenColorsAreForced`
- [x] A row timeline lays its events out across, with every dot on one line joined to the next, and scrolls sideways when it's wider than its box. `TimelineTests.RowTimeline_ShouldLineUpItsDotsAndScrollSideways_WhenNarrowerThanItsEvents`
- [x] In a row, what sits above the line ends at it, so a short event's text is beside its dot while a taller one sets the row's height. `TimelineTests.RowTimeline_ShouldEndEachEventJustOverItsDot_WhenItsEventsDifferInHeight`, `TimelineTests.RowTimeline_ShouldKeepTheTextOnBothSidesNextToTheLine_WhenTheSidesDifferInHeight`
- [x] `Position` puts the events after the line, before it, or on each side in turn, and opposite content sits across the line from its event. `TimelineTests.Timeline_ShouldPutItsEventsAndOppositeContentOnTheirSides_WhenTheWindowIsWide`, `TimelineTests.StartTimeline_ShouldPutItsEventsBeforeTheLine_WhenGivenStart`, `TbTimelineTests.Render_ShouldMarkTheListWithItsPositionAndRow_WhenGivenAPositionAndRow`
- [x] An alternating column timeline folds into one column on a window narrower than 768px. `TimelineTests.AlternateTimeline_ShouldFoldIntoOneColumn_WhenTheWindowIsNarrowerThanTheMediumBreakpoint`
- [x] In right-to-left text, the sides of the line and the order of a row swap. `TimelineTests.Timeline_ShouldMirrorItsSidesAndRow_WhenRightToLeft`
- [x] With opposite content, the event's time moves there, above it; without, the time stays above the title. `TbTimelineTests.Render_ShouldMoveTheTimeAboveTheOppositeContent_WhenGivenOppositeContentAndATime`, `TbTimelineTests.Render_ShouldShowOnlyTheOppositeContent_WhenGivenOppositeContentWithoutATime`

## Touch

Nothing of its own.

## Focus

- [x] Screen readers hear a list of events in order, each by its time, title and content, without the dots. `TbTimelineTests.Render_ShouldListTheEventsInOrder_WhenGivenEvents`
- [x] Whatever side an event is shown on, the markup keeps the events in the order given, and an event's time and opposite content come before its title. `TbTimelineTests.Render_ShouldMoveTheTimeAboveTheOppositeContent_WhenGivenOppositeContentAndATime`
- [x] With `Reverse`, the list carries `reversed` for code that reads it, and the events keep the order the app gives, so screen readers announce each event's position in the order shown. `TbTimelineTests.Render_ShouldMarkTheListReversedAndKeepTheGivenOrder_WhenGivenReverse`
- [x] A time is in a `time` element whose `datetime` is ISO 8601, whatever the culture. `TbTimelineTests.Render_ShouldShowTheTimeInTheCurrentCultureForPeopleAndInIsoForMachines_WhenGivenATime`
- [x] A time shows in the shared time zone: a cascaded `TimeZoneInfo`, else the app's, else the clock's local zone. `TbTimestampTests.TimelineItem_ShouldShowItsTimeInTheCascadedTimeZone_WhenOneIsCascaded`

## Not applicable

- Reordering the events for `Reverse`: the app lists them newest first, so what shows and what's read stay in the same order.
- Loading older events as people scroll: the app renders the events it has, and adds a button for more.
