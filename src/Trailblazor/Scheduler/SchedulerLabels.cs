namespace Trailblazor;

/// <summary>The words a <see cref="TbScheduler{TEvent}"/> shows and says to screen readers. Leave any of them null for
/// the app's text for the matching <see cref="TbStrings"/> key.</summary>
public sealed record SchedulerLabels
{
    /// <summary>The button that shows the period with today, for <see cref="TbStrings.SchedulerToday"/>.</summary>
    public string? Today { get; init; }

    /// <summary>Names the button that shows the day before in the day view, for
    /// <see cref="TbStrings.SchedulerPreviousDay"/>.</summary>
    public string? PreviousDay { get; init; }

    /// <summary>Names the button that shows the day after in the day view, for
    /// <see cref="TbStrings.SchedulerNextDay"/>.</summary>
    public string? NextDay { get; init; }

    /// <summary>Names the button that shows the week before in the week and work week views, for
    /// <see cref="TbStrings.SchedulerPreviousWeek"/>.</summary>
    public string? PreviousWeek { get; init; }

    /// <summary>Names the button that shows the week after in the week and work week views, for
    /// <see cref="TbStrings.SchedulerNextWeek"/>.</summary>
    public string? NextWeek { get; init; }

    /// <summary>Names the button that shows the month before in the month view, for
    /// <see cref="TbStrings.SchedulerPreviousMonth"/>.</summary>
    public string? PreviousMonth { get; init; }

    /// <summary>Names the button that shows the month after in the month view, for
    /// <see cref="TbStrings.SchedulerNextMonth"/>.</summary>
    public string? NextMonth { get; init; }

    /// <summary>The day view's button, for <see cref="TbStrings.SchedulerDay"/>.</summary>
    public string? Day { get; init; }

    /// <summary>The week view's button, for <see cref="TbStrings.SchedulerWeek"/>.</summary>
    public string? Week { get; init; }

    /// <summary>The work week view's button, for <see cref="TbStrings.SchedulerWorkWeek"/>.</summary>
    public string? WorkWeek { get; init; }

    /// <summary>The month view's button, for <see cref="TbStrings.SchedulerMonth"/>.</summary>
    public string? Month { get; init; }

    /// <summary>The agenda view's button, for <see cref="TbStrings.SchedulerAgenda"/>.</summary>
    public string? Agenda { get; init; }

    /// <summary>The button a narrow week, work week or month shows to switch to the agenda, for
    /// <see cref="TbStrings.SchedulerShowAgenda"/>.</summary>
    public string? ShowAgenda { get; init; }

    /// <summary>What the agenda says when the period has no events, for <see cref="TbStrings.SchedulerNoEvents"/>.
    /// </summary>
    public string? NoEvents { get; init; }

    /// <summary>Names the group of view buttons, for <see cref="TbStrings.SchedulerViews"/>.</summary>
    public string? Views { get; init; }

    /// <summary>The header of the row of all-day cells, for <see cref="TbStrings.SchedulerAllDay"/>.</summary>
    public string? AllDay { get; init; }

    /// <summary>Names an all-day event, with <c>{0}</c> for its text, for
    /// <see cref="TbStrings.SchedulerAllDayItem"/>.</summary>
    public string? AllDayItem { get; init; }

    /// <summary>Ends the name of a slot in an hour the clocks skip, for
    /// <see cref="TbStrings.SchedulerNoSuchTime"/>.</summary>
    public string? NoSuchTime { get; init; }

    /// <summary>Ends the name of a slot that holds events, with <c>{0}</c> for how many start in it, for
    /// <see cref="TbStrings.SchedulerEvents"/>.</summary>
    public string? Events { get; init; }

    /// <summary>Ends the name of a slot where one event starts, with <c>{0}</c>, if used, for the number. Leave it null
    /// for the app's text for <see cref="TbStrings.SchedulerEventsOne"/>.</summary>
    public string? EventsOne { get; init; }

    /// <summary>The button under a month day's events that lists them all, with <c>{0}</c> for how many more there
    /// are, for <see cref="TbStrings.SchedulerMore"/>.</summary>
    public string? More { get; init; }

    /// <summary>The shorter text a timeline slot's "+N more" button shows, with <c>{0}</c> for how many more there
    /// are, for <see cref="TbStrings.SchedulerMoreCount"/>. <see cref="More"/> stays the button's name, so its text
    /// should contain this one.</summary>
    public string? MoreCount { get; init; }

    /// <summary>A range of times or dates, with <c>{0}</c> for its start and <c>{1}</c> for its end, for
    /// <see cref="TbStrings.SchedulerRange"/>.</summary>
    public string? Range { get; init; }

    /// <summary>Joins the parts of a slot's or an event's name, with <c>{0}</c> and <c>{1}</c> for the parts, for
    /// <see cref="TbStrings.SchedulerJoin"/>.</summary>
    public string? Join { get; init; }

    /// <summary>Names the zone when the app gives no abbreviation for it, in the grid's corner and after a time in an
    /// hour the clocks repeat, with <c>{0}</c> for the offset, such as "−5", for <see cref="TbStrings.SchedulerZone"/>.</summary>
    public string? Zone { get; init; }

    /// <summary>Said as Space picks up an event to move it, with <c>{0}</c> for its text, for
    /// <see cref="TbStrings.SchedulerPickedUp"/>.</summary>
    public string? PickedUp { get; init; }

    /// <summary>Added to <see cref="PickedUp"/> when the event can be resized, for
    /// <see cref="TbStrings.SchedulerResizeKeys"/>.</summary>
    public string? ResizeKeys { get; init; }

    /// <summary>Said when a picked-up event goes back where it was, with <c>{0}</c> for its text, for
    /// <see cref="TbStrings.SchedulerPutBack"/>.</summary>
    public string? PutBack { get; init; }

    /// <summary>Said after an event moves or is resized, with <c>{0}</c> for its text and <c>{1}</c> for its new time,
    /// for <see cref="TbStrings.SchedulerMoved"/>.</summary>
    public string? Moved { get; init; }

    /// <summary>The event menu's item that opens a dialog for a new start and end, for
    /// <see cref="TbStrings.SchedulerChangeTime"/>.</summary>
    public string? ChangeTime { get; init; }

    /// <summary>The title of the change time dialog, with <c>{0}</c> for the event's text, for
    /// <see cref="TbStrings.SchedulerChangeTimeTitle"/>.</summary>
    public string? ChangeTimeTitle { get; init; }

    /// <summary>The button that saves the change time dialog, for
    /// <see cref="TbStrings.SchedulerChangeTimeSave"/>.</summary>
    public string? ChangeTimeSave { get; init; }

    /// <summary>The button that cancels the change time dialog, for <see cref="TbStrings.DialogCancel"/>.</summary>
    public string? ChangeTimeCancel { get; init; }

    /// <summary>Labels the change time dialog's start field, for <see cref="TbStrings.SchedulerStart"/>.</summary>
    public string? Start { get; init; }

    /// <summary>Labels the change time dialog's end field, for <see cref="TbStrings.SchedulerEnd"/>.</summary>
    public string? End { get; init; }

    /// <summary>Labels the first day field of an all-day event's change time dialog, for
    /// <see cref="TbStrings.SchedulerFirstDay"/>.</summary>
    public string? FirstDay { get; init; }

    /// <summary>Labels the last day field of an all-day event's change time dialog, for
    /// <see cref="TbStrings.SchedulerLastDay"/>.</summary>
    public string? LastDay { get; init; }

    /// <summary>The change time dialog's error when the end isn't after the start, for
    /// <see cref="TbStrings.SchedulerEndBeforeStart"/>.</summary>
    public string? EndBeforeStart { get; init; }

    /// <summary>Names the menu an event opens on right-click, long press, Shift+F10 or the context menu key, for
    /// <see cref="TbStrings.SchedulerEventActions"/>.</summary>
    public string? EventActions { get; init; }

    /// <summary>Names the menu in place of <see cref="EventActions"/> when <c>SlotMenuTemplate</c> gives the slots one
    /// too, for <see cref="TbStrings.SchedulerCalendarActions"/>.</summary>
    public string? CalendarActions { get; init; }

    /// <summary>Describes the keys of an event that can be moved, for
    /// <see cref="TbStrings.SchedulerMoveHint"/>.</summary>
    public string? MoveHint { get; init; }

    /// <summary>Describes the keys of an event that has a menu but can't be picked up, for
    /// <see cref="TbStrings.SchedulerMenuHint"/>.</summary>
    public string? MenuHint { get; init; }

    /// <summary>Describes the keys of a grid whose slots have a menu, for
    /// <see cref="TbStrings.SchedulerSlotMenuHint"/>.</summary>
    public string? SlotMenuHint { get; init; }

    /// <summary>The change time dialog's error when the app's <c>CanMove</c> refuses the time without a reason, for
    /// <see cref="TbStrings.SchedulerCantMove"/>.</summary>
    public string? CantMove { get; init; }

    /// <summary>The timeline view's button, for <see cref="TbStrings.SchedulerTimeline"/>.</summary>
    public string? Timeline { get; init; }

    /// <summary>Heads the timeline's column of resource names and labels the change time dialog's resource field, for
    /// <see cref="TbStrings.SchedulerResource"/>.</summary>
    public string? Resource { get; init; }

    /// <summary>Names the button that shows the days before in a timeline that shows neither 1 nor 7 days, for
    /// <see cref="TbStrings.SchedulerPreviousPeriod"/>.</summary>
    public string? PreviousPeriod { get; init; }

    /// <summary>Names the button that shows the days after in a timeline that shows neither 1 nor 7 days, for
    /// <see cref="TbStrings.SchedulerNextPeriod"/>.</summary>
    public string? NextPeriod { get; init; }

    /// <summary>Added to <see cref="PickedUp"/> in the timeline when the event can be resized, for
    /// <see cref="TbStrings.SchedulerResizeAlongKeys"/>.</summary>
    public string? ResizeAlongKeys { get; init; }

    /// <summary>Ends the name of an event that repeats, for <see cref="TbStrings.SchedulerRepeats"/>.</summary>
    public string? Repeats { get; init; }

    /// <summary>The title of the dialog that asks which events of a series a move changes, with <c>{0}</c> for the
    /// event's text, for <see cref="TbStrings.SchedulerScopeTitle"/>.</summary>
    public string? ScopeTitle { get; init; }

    /// <summary>Names that dialog's group of choices, for <see cref="TbStrings.SchedulerScope"/>.</summary>
    public string? Scope { get; init; }

    /// <summary>The choice that changes only the event moved, for <see cref="TbStrings.SchedulerThisEvent"/>.
    /// </summary>
    public string? ThisEvent { get; init; }

    /// <summary>The choice that changes the event moved and the series' later events, for
    /// <see cref="TbStrings.SchedulerThisAndFollowing"/>.</summary>
    public string? ThisAndFollowing { get; init; }

    /// <summary>The choice that changes every event of the series, for <see cref="TbStrings.SchedulerAllEvents"/>.
    /// </summary>
    public string? AllEvents { get; init; }

    /// <summary>The button that confirms the choice, for <see cref="TbStrings.DialogConfirm"/>.</summary>
    public string? ScopeConfirm { get; init; }

    /// <summary>The button that cancels the move, for <see cref="TbStrings.DialogCancel"/>.</summary>
    public string? ScopeCancel { get; init; }

    /// <summary>Shown and announced when the events couldn't load, for <see cref="TbStrings.SchedulerLoadFailed"/>.
    /// </summary>
    public string? LoadFailed { get; init; }

    /// <summary>The button that loads the events again after a failure, for <see cref="TbStrings.SchedulerRetry"/>.
    /// </summary>
    public string? Retry { get; init; }
}
