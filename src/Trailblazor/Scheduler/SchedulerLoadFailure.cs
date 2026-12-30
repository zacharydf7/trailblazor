namespace Trailblazor;

/// <summary>A failed load of a <see cref="TbScheduler{TEvent}"/>'s events, given to its
/// <see cref="TbScheduler{TEvent}.FailedContent"/>.</summary>
/// <param name="Exception">What the <see cref="TbScheduler{TEvent}.DataProvider"/> threw.</param>
/// <param name="RetryAsync">Loads the period's events again, keeping the failure in view until the load finishes. Hand
/// it to a button's <c>OnClick</c>, so the button shows that it's busy meanwhile.</param>
public sealed record SchedulerLoadFailure(Exception Exception, Func<Task> RetryAsync);
