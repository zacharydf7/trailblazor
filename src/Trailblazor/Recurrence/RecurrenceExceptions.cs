namespace Trailblazor;

/// <summary>The occurrences of a recurring series that differ from its rule: those removed, its <c>EXDATE</c>s, and
/// those moved, each known by its <c>RECURRENCE-ID</c>, the start the rule gave it.</summary>
public sealed class RecurrenceExceptions
{
    internal static readonly RecurrenceExceptions None = new();

    /// <summary>The starts the rule gives the occurrences that were removed, as <c>EXDATE</c> lists them.</summary>
    // Source-generated JSON code sets a property to null when the JSON leaves it out.
    public IReadOnlyCollection<DateTimeOffset> Excluded { get; init => field = value ?? []; } = [];

    /// <summary>The occurrences that were moved: the start the rule gives each, its <c>RECURRENCE-ID</c>, with the
    /// start it has now.</summary>
    public IReadOnlyDictionary<DateTimeOffset, DateTimeOffset> Changed
    {
        get;
        init => field = value ?? new Dictionary<DateTimeOffset, DateTimeOffset>();
    } = new Dictionary<DateTimeOffset, DateTimeOffset>();
}
