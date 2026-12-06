namespace Trailblazor;

/// <summary>One occurrence of a recurring series, from <see cref="Recurrence.Occurrences"/>.</summary>
/// <param name="Start">When it starts: where the rule puts it, or where <see cref="RecurrenceExceptions.Changed"/>
/// moved it.</param>
/// <param name="OriginalStart">Where the rule puts it, which names it within the series as its <c>RECURRENCE-ID</c>
/// does. It's the key to pass to <see cref="RecurrenceExceptions"/> to remove or move it, and to
/// <see cref="Recurrence.Split"/>.</param>
public readonly record struct RecurrenceOccurrence(DateTimeOffset Start, DateTimeOffset OriginalStart);
