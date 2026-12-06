namespace Trailblazor;

/// <summary>A recurring series split in two at one of its occurrences, for a change to "this and following" events:
/// from <see cref="Recurrence.Split"/>.</summary>
/// <param name="Before">The rule for the occurrences before the split, ending with the last of them; null when the
/// split is at the first occurrence, so nothing comes before it.</param>
/// <param name="BeforeExceptions">The exceptions to the occurrences before the split.</param>
/// <param name="Following">The rule for a new series from the split on. It repeats as the old one did, and a
/// <c>COUNT</c> counts only what's left.</param>
/// <param name="FollowingStart">The start of the new series' first occurrence, at the wall time the rule gives it.
/// If the clocks skipped that hour, such as 2:30 on the day they go forward, it's 2:30 with the offset from before
/// the gap: the same instant as 3:30, and the new series stays at 2:30 on later days. Store it with its offset, or as
/// its wall time with the series' zone, not converted to UTC or another offset.</param>
/// <param name="FollowingExceptions">The exceptions to the occurrences from the split on.</param>
public sealed record RecurrenceSplit(Recurrence? Before, RecurrenceExceptions BeforeExceptions, Recurrence Following,
    DateTimeOffset FollowingStart, RecurrenceExceptions FollowingExceptions);
