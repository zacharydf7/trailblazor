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

    /// <summary>A range of times or dates, with <c>{0}</c> for its start and <c>{1}</c> for its end, for
    /// <see cref="TbStrings.SchedulerRange"/>.</summary>
    public string? Range { get; init; }

    /// <summary>Joins the parts of a slot's or an event's name, with <c>{0}</c> and <c>{1}</c> for the parts, for
    /// <see cref="TbStrings.SchedulerJoin"/>.</summary>
    public string? Join { get; init; }

    /// <summary>Names the zone when the app gives no abbreviation for it, in the grid's corner and after a time in an
    /// hour the clocks repeat, with <c>{0}</c> for the offset, such as "−5", for <see cref="TbStrings.SchedulerZone"/>.</summary>
    public string? Zone { get; init; }
}
