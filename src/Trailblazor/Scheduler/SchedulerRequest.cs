namespace Trailblazor;

/// <summary>What a <see cref="TbScheduler{TEvent}"/> asks its <c>DataProvider</c> for: the events that overlap the
/// period it shows.</summary>
/// <param name="Start">The first instant shown: midnight of the first day, in the scheduler's time zone.</param>
/// <param name="End">The instant just after the last one shown: midnight after the last day. The range is half-open,
/// so an event that ends exactly at <paramref name="Start"/> or starts exactly at <paramref name="End"/> isn't
/// shown.</param>
public sealed record SchedulerRequest(DateTimeOffset Start, DateTimeOffset End)
{
    /// <summary>The keys of the resources the timeline view draws, as it draws only the rows in view and some either
    /// side, so the app loads only their events. In the other views, the keys of all the <c>Resources</c>. Empty when
    /// the scheduler has none.</summary>
    public IReadOnlyList<object> ResourceKeys { get; init; } = [];

    /// <summary>Whether the other request has the same start and end and names the same resources, in the same
    /// order.</summary>
    public bool Equals(SchedulerRequest? other) => other is not null && Start == other.Start && End == other.End
        && ResourceKeys.SequenceEqual(other.ResourceKeys);

    /// <summary>A hash code that equal requests share.</summary>
    public override int GetHashCode() => HashCode.Combine(Start, End, ResourceKeys.Count);
}
