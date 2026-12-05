namespace Trailblazor;

/// <summary>How a <see cref="TbScheduler{TEvent}"/> lays out its period.</summary>
public enum SchedulerView
{
    /// <summary>One day, as a column of time slots.</summary>
    Day,

    /// <summary>The seven days of the week that holds the date, from the culture's first day of the week.</summary>
    Week,

    /// <summary>Monday to Friday of the week that holds the date.</summary>
    WorkWeek,

    /// <summary>The month that holds the date, as weeks of days from the culture's first day of the week, with each
    /// day's events stacked in its cell.</summary>
    Month,
}
