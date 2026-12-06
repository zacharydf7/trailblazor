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
}
