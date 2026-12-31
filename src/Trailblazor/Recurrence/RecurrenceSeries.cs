using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trailblazor;

/// <summary>A recurring event: its <see cref="Recurrence"/> rule, when its first occurrence starts, how long each
/// occurrence lasts, the zone it repeats in and its removed and moved occurrences. <see cref="Occurrences"/> lists when
/// it happens, and <see cref="Exclude"/>, <see cref="SplitAt"/> and <see cref="MoveAll"/> make the change each
/// <see cref="RecurrenceScope"/> asks for, so an app saves a user's move in a few lines. A scheduler's
/// <c>ItemRecurrence</c> returns one for each series it shows. <c>System.Text.Json</c> writes a series and reads it back,
/// with the rule as its RRULE text and the zone as its IANA ID.</summary>
/// <param name="Rule">How the event repeats.</param>
/// <param name="Start">When the first occurrence starts. Each occurrence keeps its wall time in
/// <paramref name="TimeZone"/>.</param>
/// <param name="Length">How long each occurrence lasts.</param>
/// <param name="TimeZone">The zone the series repeats in, such as the one it was created in.</param>
public sealed record RecurrenceSeries([property: JsonRequired] Recurrence Rule,
    [property: JsonRequired] DateTimeOffset Start,
    [property: JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)] TimeSpan Length,
    [property: JsonRequired, JsonConverter(typeof(TimeZoneJsonConverter))] TimeZoneInfo TimeZone) : IJsonOnDeserialized
{
    /// <summary>The occurrences removed or moved; none unless set.</summary>
    // Source-generated JSON code sets a property to null when the JSON leaves it out.
    public RecurrenceExceptions Exceptions { get; init => field = value ?? RecurrenceExceptions.None; } =
        RecurrenceExceptions.None;

    // A required part must be there, but the serializer takes null for it.
    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Rule is null || TimeZone is null)
        {
            throw new JsonException($"A series in JSON must have a {(Rule is null ? nameof(Rule) : nameof(TimeZone))}.");
        }
    }

    /// <summary>Lists the occurrences that overlap a range, in order of their starts: those that start in it, and
    /// those that start before it and run into it.</summary>
    /// <param name="from">The first instant of the range.</param>
    /// <param name="to">The instant just after the range, which is half-open.</param>
    /// <exception cref="InvalidOperationException">More than <see cref="Recurrence.MaxOccurrences"/> occurrences
    /// overlap the range.</exception>
    public IReadOnlyList<RecurrenceOccurrence> Occurrences(DateTimeOffset from, DateTimeOffset to) => Rule.Occurrences(
        Start, TimeZone, Length > TimeSpan.Zero ? from - Length + TimeSpan.FromTicks(1) : from, to, Exceptions);

    /// <summary>Takes one occurrence out of the series, for a change to "this event". Save the occurrence at its new
    /// time as an event of its own.</summary>
    /// <param name="originalStart">The occurrence, by the start the rule gives it: its
    /// <see cref="RecurrenceOccurrence.OriginalStart"/>.</param>
    public RecurrenceSeries Exclude(DateTimeOffset originalStart) => this with
    {
        Exceptions = new()
        {
            Excluded = [.. Exceptions.Excluded.Where(excluded => excluded != originalStart), originalStart],
            Changed = Exceptions.Changed.Where(change => change.Key != originalStart).ToDictionary(),
        },
    };

    /// <summary>Splits the series at one occurrence, for a change to "this and following" events, with
    /// <see cref="Recurrence.Split"/>: the series before it ends with the last occurrence before it, and a new series
    /// starts with the occurrence at its new time, moved as <see cref="MoveAll"/> moves a series.</summary>
    /// <param name="originalStart">The occurrence changed, by its <see cref="RecurrenceOccurrence.OriginalStart"/>.
    /// </param>
    /// <param name="start">When the occurrence starts after the change.</param>
    /// <param name="end">When it ends after the change, which sets the new series' <see cref="Length"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="originalStart"/> isn't an occurrence of the series, or the
    /// move is one <see cref="MoveAll"/> refuses.</exception>
    public RecurrenceSeriesSplit SplitAt(DateTimeOffset originalStart, DateTimeOffset start, DateTimeOffset end)
    {
        var split = Rule.Split(Start, TimeZone, originalStart, Exceptions);
        var following = new RecurrenceSeries(split.Following, split.FollowingStart, Length, TimeZone)
        {
            Exceptions = split.FollowingExceptions,
        };
        return new(split.Before is null ? null : this with { Rule = split.Before, Exceptions = split.BeforeExceptions },
            following.MoveAll(originalStart, start, end));
    }

    /// <summary>Moves the whole series as one occurrence moved, for a change to "all events": every occurrence moves
    /// by as many days as that occurrence did, to its new time of day, and takes its new length.</summary>
    /// <remarks>On another day, the rule follows the occurrence: <c>BYDAY</c>'s weekdays move by as many days, and an
    /// ordinal that named the occurrence's date, such as the third Tuesday, names the new date's place, such as the
    /// third Wednesday. <c>BYMONTHDAY</c>'s days and <c>BYMONTH</c>'s months move the same way, and <c>UNTIL</c> by as
    /// much as the first occurrence, rounded up to a whole second. Removed and moved occurrences keep their places in
    /// the series; the occurrence's own earlier move is dropped.</remarks>
    /// <param name="originalStart">The occurrence the user moved, by its
    /// <see cref="RecurrenceOccurrence.OriginalStart"/>.</param>
    /// <param name="start">When that occurrence starts after the move.</param>
    /// <param name="end">When it ends after the move.</param>
    /// <exception cref="ArgumentException"><paramref name="end"/> comes before <paramref name="start"/>, or the move
    /// takes another of <c>BYMONTHDAY</c>'s days past the end of a month.</exception>
    public RecurrenceSeries MoveAll(DateTimeOffset originalStart, DateTimeOffset start, DateTimeOffset end)
    {
        if (end < start)
        {
            throw new ArgumentException("The end comes before the start.", nameof(end));
        }

        var (oldWall, newWall) = (WallOf(originalStart), TimeZoneInfo.ConvertTime(start, TimeZone).DateTime);
        var (from, to) = (DateOnly.FromDateTime(oldWall), DateOnly.FromDateTime(newWall));
        var days = to.DayNumber - from.DayNumber;
        DateTimeOffset Moved(DateTimeOffset instant) =>
            WallTime.ToInstant(WallOf(instant).Date.AddDays(days) + newWall.TimeOfDay, TimeZone);
        DateTime MovedWall(DateTime wall) => wall.AddDays(days) + (newWall.TimeOfDay - WallOf(Start).TimeOfDay);
        var first = Moved(Start);
        // A UTC end moves by wall time too, as the occurrences do, so a clock change between them keeps the last one.
        var until = Rule.Until switch
        {
            { Kind: DateTimeKind.Utc } instant => Recurrence.WholeSecond(WallTime.ToInstant(
                MovedWall(TimeZoneInfo.ConvertTimeFromUtc(instant, TimeZone)), TimeZone).UtcDateTime),
            { } wall => Recurrence.WholeSecond(MovedWall(wall)),
            null => (DateTime?)null,
        };
        var rule = new Recurrence(Rule.Frequency, Rule.Interval, Rule.Count, until,
            Rule.ByDay.Select(day => MovedDay(day, from, to)),
            Rule.ByMonthDay.Select(day => MovedMonthDay(day, from, to)),
            Rule.ByMonth.Select(month => (month - 1 + to.Month - from.Month + 12) % 12 + 1), Rule.BySetPosition,
            Rule.WeekStart);
        return new(rule, first, end - start, TimeZone)
        {
            Exceptions = new()
            {
                Excluded = [.. Exceptions.Excluded.Select(Moved)],
                Changed = Exceptions.Changed.Where(change => change.Key != originalStart)
                    .ToDictionary(change => Moved(change.Key), change => change.Value),
            },
        };
    }

    // A start's wall time in the zone; one written with the offset from before a gap keeps its own, as the rule does.
    private DateTime WallOf(DateTimeOffset instant) => WallTime.ToInstant(instant.DateTime, TimeZone) == instant
        ? instant.DateTime : TimeZoneInfo.ConvertTime(instant, TimeZone).DateTime;

    // A weekday moved with the occurrence on from to to; an ordinal that named from's place names to's.
    private RecurrenceDay MovedDay(RecurrenceDay day, DateOnly from, DateOnly to)
    {
        var weekday = (DayOfWeek)(((int)day.Day + (int)to.DayOfWeek - (int)from.DayOfWeek + 7) % 7);
        var (place, fromEnd) = PlaceOf(from);
        if (day.Day != from.DayOfWeek || (day.Ordinal != place && day.Ordinal != fromEnd))
        {
            return new(weekday, day.Ordinal);
        }

        var (newPlace, newFromEnd) = PlaceOf(to);
        return new(weekday, day.Ordinal > 0 ? newPlace : newFromEnd);
    }

    // A date's place among the same weekdays of its month, or of its year for a yearly rule without BYMONTH, counted
    // from the start and from the end, where -1 is the last.
    private (int Place, int FromEnd) PlaceOf(DateOnly date)
    {
        var inYear = Rule.Frequency == RecurrenceFrequency.Yearly && Rule.ByMonth.Count == 0;
        var (day, length) = inYear ? (date.DayOfYear, DateTime.IsLeapYear(date.Year) ? 366 : 365)
            : (date.Day, DateTime.DaysInMonth(date.Year, date.Month));
        return ((day - 1) / 7 + 1, -((length - day) / 7 + 1));
    }

    private static int MovedMonthDay(int day, DateOnly from, DateOnly to)
    {
        var moved = day > 0 ? day + to.Day - from.Day : day + FromEnd(to) - FromEnd(from);
        return (day > 0 ? moved is >= 1 and <= 31 : moved is >= -31 and <= -1) ? moved
            : throw new ArgumentException($"Moving the series takes BYMONTHDAY={day} past the end of a month.");
    }

    private static int FromEnd(DateOnly date) => date.Day - DateTime.DaysInMonth(date.Year, date.Month) - 1;
}

/// <summary>A recurring series split for a change to "this and following" events, from
/// <see cref="RecurrenceSeries.SplitAt"/>.</summary>
/// <param name="Before">The series before the occurrence changed, which now ends with the last occurrence before it;
/// null when the change was to the first occurrence, so nothing is left before it. Save it in place of the old series,
/// or delete the old series when it's null.</param>
/// <param name="Following">A new series that starts with the occurrence changed, at its new time. Save it as a new
/// series.</param>
public sealed record RecurrenceSeriesSplit(RecurrenceSeries? Before, RecurrenceSeries Following);
