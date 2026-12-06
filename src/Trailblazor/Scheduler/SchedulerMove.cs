namespace Trailblazor;

/// <summary>An event a user moved or resized in a <see cref="TbScheduler{TEvent}"/>, by dragging it, with the keys or
/// with "Change time…". The app saves it in <c>OnMove</c>; the scheduler then shows what the app's data says.</summary>
/// <param name="Item">The event.</param>
/// <param name="Start">When the event starts after the move. An event dropped in an hour the clocks skip starts after
/// it.</param>
/// <param name="End">When the event ends after the move. Unless the event was resized, it keeps its length, as elapsed
/// time.</param>
public sealed record SchedulerMove<TEvent>(TEvent Item, DateTimeOffset Start, DateTimeOffset End)
{
    /// <summary>When the event started before the move.</summary>
    public DateTimeOffset OldStart { get; init; }

    /// <summary>When the event ended before the move.</summary>
    public DateTimeOffset OldEnd { get; init; }

    /// <summary>The key of the resource the event is on after the move, the same as <see cref="OldResourceKey"/> unless
    /// the user moved it to another resource's row or column. Null when the scheduler has no
    /// <c>ItemResource</c>.</summary>
    public object? ResourceKey { get; init; }

    /// <summary>The key of the resource the event was on before the move.</summary>
    public object? OldResourceKey { get; init; }

    /// <summary>Whether only the end changed, as when the user drags the event's bottom edge.</summary>
    public bool Resized { get; init; }

    /// <summary>Which events of the series the user chose to change, for an event that repeats: only this one, this
    /// one and those after it, or all of them. Null for an event that doesn't repeat, and in the checks
    /// <c>CanMove</c> gets while a recurring event is dragged or moved by the keys, before the user has
    /// chosen.</summary>
    public RecurrenceScope? Scope { get; init; }

    /// <summary>The series event the moved event is an occurrence of, when the scheduler's <c>ItemRecurrence</c>
    /// expanded it; otherwise the default. It's the series event as shown when the user began the move, so an app
    /// whose events can change meanwhile should match it by its own key.</summary>
    public TEvent? Series { get; init; }

    /// <summary>The start the series' rule gives the moved occurrence, its <c>RECURRENCE-ID</c>, when the scheduler's
    /// <c>ItemRecurrence</c> expanded it: pass it to <see cref="RecurrenceSeries.Exclude"/>,
    /// <see cref="RecurrenceSeries.SplitAt"/> or <see cref="RecurrenceSeries.MoveAll"/>. Null otherwise; an app that
    /// expands its series in a <c>DataProvider</c> keeps it on the event.</summary>
    public DateTimeOffset? OriginalStart { get; init; }
}
