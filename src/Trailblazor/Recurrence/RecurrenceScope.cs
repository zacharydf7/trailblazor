namespace Trailblazor;

/// <summary>Which events of a recurring series a change applies to, as a user chooses when moving one of them in a
/// <see cref="TbScheduler{TEvent}"/>, which passes it in <see cref="SchedulerMove{TEvent}.Scope"/>.</summary>
public enum RecurrenceScope
{
    /// <summary>Only the occurrence changed: <see cref="RecurrenceSeries.Exclude"/> takes it out of the series, so the
    /// app can save it as an event of its own.</summary>
    ThisEvent,

    /// <summary>The occurrence changed and every one after it: <see cref="RecurrenceSeries.SplitAt"/> ends the series
    /// before it and starts a new one there.</summary>
    ThisAndFollowing,

    /// <summary>Every occurrence of the series: <see cref="RecurrenceSeries.MoveAll"/> moves the whole series.
    /// </summary>
    AllEvents,
}
