namespace Trailblazor;

/// <summary>What a <see cref="TbScheduler{TEvent}"/> asks its <c>DataProvider</c> for: the events that overlap the
/// period it shows.</summary>
/// <param name="Start">The first instant shown: midnight of the first day, in the scheduler's time zone.</param>
/// <param name="End">The instant just after the last one shown: midnight after the last day. The range is half-open,
/// so an event that ends exactly at <paramref name="Start"/> or starts exactly at <paramref name="End"/> isn't
/// shown.</param>
public sealed record SchedulerRequest(DateTimeOffset Start, DateTimeOffset End);
