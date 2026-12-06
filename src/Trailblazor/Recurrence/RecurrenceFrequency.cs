namespace Trailblazor;

/// <summary>How often a <see cref="Recurrence"/> repeats: its RRULE's <c>FREQ</c>.</summary>
public enum RecurrenceFrequency
{
    /// <summary>Every day, or every <see cref="Recurrence.Interval"/> days: <c>FREQ=DAILY</c>.</summary>
    Daily,

    /// <summary>Every week, or every <see cref="Recurrence.Interval"/> weeks: <c>FREQ=WEEKLY</c>.</summary>
    Weekly,

    /// <summary>Every month, or every <see cref="Recurrence.Interval"/> months: <c>FREQ=MONTHLY</c>.</summary>
    Monthly,

    /// <summary>Every year, or every <see cref="Recurrence.Interval"/> years: <c>FREQ=YEARLY</c>.</summary>
    Yearly,
}
