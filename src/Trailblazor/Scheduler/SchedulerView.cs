namespace Trailblazor;

/// <summary>How a <see cref="TbScheduler{TEvent}"/> lays out its period.</summary>
public enum SchedulerView
{
    /// <summary>One day, as a column of time slots.</summary>
    Day,

    /// <summary>The seven days of the week that holds the date, from the culture's first day of the week.</summary>
    Week,

    /// <summary>The <c>WorkDays</c> of the week that holds the date, Monday to Friday unless set.</summary>
    WorkWeek,

    /// <summary>The month that holds the date, as weeks of days from the culture's first day of the week, with each
    /// day's events stacked in its cell.</summary>
    Month,

    /// <summary>Seven days from the date as a list: a heading for each day that has events, followed by its events
    /// in order. It suits screen readers and narrow screens, and prints well.</summary>
    Agenda,

    /// <summary>A row for each of the scheduler's <c>Resources</c>, with time running across in slots, over
    /// <c>TimelineDays</c> days from the date.</summary>
    Timeline,
}
