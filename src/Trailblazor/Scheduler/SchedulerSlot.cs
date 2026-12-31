namespace Trailblazor;

/// <summary>The slots a user selected in a <see cref="TbScheduler{TEvent}"/>, or opened its
/// <see cref="TbScheduler{TEvent}.SlotMenuTemplate"/> on, such as for a new event.</summary>
/// <param name="Start">When the first slot starts, in the scheduler's time zone. A slot in an hour the clocks skip
/// starts after the skipped hour, as a calendar reads that time.</param>
/// <param name="End">When the last slot ends.</param>
/// <param name="AllDay">Whether it's a day's all-day cell, or a day in the month view.
/// <paramref name="Start"/> is then midnight that day and <paramref name="End"/> midnight the next.</param>
public sealed record SchedulerSlot(DateTimeOffset Start, DateTimeOffset End, bool AllDay)
{
    /// <summary>The key of the resource whose row or column the slots are in, in the timeline view or in a resource's
    /// column; otherwise null.</summary>
    public object? ResourceKey { get; init; }
}
