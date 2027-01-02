namespace Trailblazor.Testing.Playwright;

/// <summary>An event a <c>TbScheduler</c> shows.</summary>
/// <param name="Text">The event's <c>ItemText</c>.</param>
/// <param name="Start">When it starts, as a wall time in the scheduler's zone, or midnight at the start of its first day
/// when it lasts all day.</param>
/// <param name="End">When it ends, as a wall time in the scheduler's zone, or the midnight after its last day when it
/// lasts all day.</param>
/// <param name="AllDay">Whether it lasts all day.</param>
public sealed record SchedulerEventInfo(string Text, DateTime Start, DateTime End, bool AllDay);
