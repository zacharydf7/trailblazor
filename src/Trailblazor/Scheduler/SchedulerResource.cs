namespace Trailblazor;

/// <summary>A resource of a <see cref="TbScheduler{TEvent}"/>, such as a room, a person or a vehicle, that events are
/// booked on. The timeline view shows a row for each, and the day, week and work week views a column for each within
/// each day when <c>ResourceColumns</c> is set.</summary>
/// <param name="Key">What tells the resource apart, as the scheduler's <c>ItemResource</c> returns it for an event,
/// such as a room's id. Keys are compared with <see cref="object.Equals(object)"/>.</param>
/// <param name="Name">What the resource shows and is named by, such as "Room A".</param>
public sealed record SchedulerResource(object Key, string Name);
