using System.Globalization;
using System.Text.Json.Serialization;

namespace Trailblazor;

/// <summary>A rule for a recurring event, in the part of RFC 5545's RRULE that calendars offer: <c>FREQ</c> daily,
/// weekly, monthly or yearly, <c>INTERVAL</c>, <c>COUNT</c> or <c>UNTIL</c>, <c>BYDAY</c>, <c>BYMONTHDAY</c>,
/// <c>BYMONTH</c>, <c>BYSETPOS</c> and <c>WKST</c>. <see cref="Parse"/> reads an RRULE, <see cref="ToString"/>
/// writes one, and <see cref="Occurrences"/> lists when the event happens. It needs no component, so it works in a
/// data provider or on a server. <c>System.Text.Json</c> writes it as its RRULE text and reads it back.</summary>
[JsonConverter(typeof(RecurrenceJsonConverter))]
public sealed class Recurrence
{
    /// <summary>The most occurrences <see cref="Occurrences"/> returns at once: 10,000. A range that holds more
    /// throws rather than returning only some.</summary>
    public const int MaxOccurrences = 10_000;

    /// <summary>Makes a rule. Each argument is the RRULE part it's named for, and a part the rule can't take, such as
    /// both a count and an end, throws an <see cref="ArgumentException"/> that names it.</summary>
    /// <param name="frequency">How often it repeats: <c>FREQ</c>.</param>
    /// <param name="interval">Every how many days, weeks, months or years: <c>INTERVAL</c>, 1 or more.</param>
    /// <param name="count">How many occurrences it has: <c>COUNT</c>, 1 or more, or null to go on.</param>
    /// <param name="until">The last time an occurrence may start: <c>UNTIL</c>. A <see cref="DateTimeKind.Local"/>
    /// time is converted to UTC. A <see cref="DateTimeKind.Utc"/> time is an instant, which RFC 5545 requires for a
    /// series in a time zone, so use one. To be lenient, an <see cref="DateTimeKind.Unspecified"/> one is read as a
    /// wall time in the series' zone, and at midnight it's written as a date.</param>
    /// <param name="byDay">The weekdays it falls on: <c>BYDAY</c>. Ordinals, such as the first Monday, need a monthly
    /// or yearly frequency.</param>
    /// <param name="byMonthDay">The days of the month it falls on: <c>BYMONTHDAY</c>, 1 to 31, or -1 for the last day
    /// to -31.</param>
    /// <param name="byMonth">The months it falls in: <c>BYMONTH</c>, 1 for January to 12.</param>
    /// <param name="bySetPosition">Which of each period's matching days it keeps: <c>BYSETPOS</c>, 1 for the first,
    /// -1 for the last, up to 366 either way. It needs <paramref name="byDay"/>, <paramref name="byMonthDay"/> or
    /// <paramref name="byMonth"/>.</param>
    /// <param name="weekStart">The day a week starts on: <c>WKST</c>, Monday unless set. It matters to a weekly rule
    /// with <paramref name="byDay"/> and an interval over 1, or with <paramref name="bySetPosition"/>.</param>
    public Recurrence(RecurrenceFrequency frequency, int interval = 1, int? count = null, DateTime? until = null,
        IEnumerable<RecurrenceDay>? byDay = null, IEnumerable<int>? byMonthDay = null, IEnumerable<int>? byMonth = null,
        IEnumerable<int>? bySetPosition = null, DayOfWeek weekStart = DayOfWeek.Monday)
    {
        Frequency = Enum.IsDefined(frequency) ? frequency
            : throw new ArgumentException("FREQ must be DAILY, WEEKLY, MONTHLY or YEARLY.");
        Interval = interval >= 1 ? interval : throw new ArgumentException("INTERVAL must be 1 or more.");
        Count = count is null or >= 1 ? count : throw new ArgumentException("COUNT must be 1 or more.");
        Until = until?.Kind == DateTimeKind.Local ? until.Value.ToUniversalTime() : until;
        ByDay = [.. (byDay ?? []).Distinct()];
        ByMonthDay = [.. (byMonthDay ?? []).Distinct()];
        ByMonth = [.. (byMonth ?? []).Distinct()];
        BySetPosition = [.. (bySetPosition ?? []).Distinct()];
        WeekStart = Enum.IsDefined(weekStart) ? weekStart : throw new ArgumentException("WKST isn't a weekday.");
        if (Count is not null && Until is not null)
        {
            throw new ArgumentException("COUNT and UNTIL can't both be set.");
        }

        if (frequency is RecurrenceFrequency.Daily or RecurrenceFrequency.Weekly && ByDay.Any(day => day.Ordinal != 0))
        {
            throw new ArgumentException("BYDAY takes an ordinal, such as 1MO, only when FREQ is MONTHLY or YEARLY.");
        }

        if (ByMonthDay.Any(day => day is 0 or < -31 or > 31))
        {
            throw new ArgumentException("BYMONTHDAY takes 1 to 31, or -1 to -31 to count from the month's end.");
        }

        if (ByMonth.Any(month => month is < 1 or > 12))
        {
            throw new ArgumentException("BYMONTH takes 1 to 12.");
        }

        if (BySetPosition.Any(position => position is 0 or < -366 or > 366))
        {
            throw new ArgumentException("BYSETPOS takes 1 to 366, or -1 to -366 to count from the end.");
        }

        if (BySetPosition.Count > 0 && ByDay.Count == 0 && ByMonthDay.Count == 0 && ByMonth.Count == 0)
        {
            throw new ArgumentException("BYSETPOS needs BYDAY, BYMONTHDAY or BYMONTH to pick from.");
        }
    }

    /// <summary>How often it repeats: <c>FREQ</c>.</summary>
    public RecurrenceFrequency Frequency { get; }

    /// <summary>Every how many days, weeks, months or years it repeats: <c>INTERVAL</c>, 1 unless set.</summary>
    public int Interval { get; }

    /// <summary>How many occurrences it has, removed ones included: <c>COUNT</c>, or null.</summary>
    public int? Count { get; }

    /// <summary>The last time an occurrence may start: <c>UNTIL</c>, or null. A <see cref="DateTimeKind.Utc"/> time is
    /// an instant, and an <see cref="DateTimeKind.Unspecified"/> one a wall time in the series' zone.</summary>
    public DateTime? Until { get; }

    /// <summary>The weekdays it falls on: <c>BYDAY</c>, empty unless set.</summary>
    public IReadOnlyList<RecurrenceDay> ByDay { get; }

    /// <summary>The days of the month it falls on: <c>BYMONTHDAY</c>, where -1 is the last day; empty unless
    /// set.</summary>
    public IReadOnlyList<int> ByMonthDay { get; }

    /// <summary>The months it falls in, 1 to 12: <c>BYMONTH</c>, empty unless set.</summary>
    public IReadOnlyList<int> ByMonth { get; }

    /// <summary>Which of each period's matching days it keeps: <c>BYSETPOS</c>, where -1 is the last; empty unless
    /// set.</summary>
    public IReadOnlyList<int> BySetPosition { get; }

    /// <summary>The day a week starts on: <c>WKST</c>, Monday unless set.</summary>
    public DayOfWeek WeekStart { get; }

    /// <summary>Reads an RRULE value, such as <c>FREQ=WEEKLY;BYDAY=MO,WE;UNTIL=20270331T000000Z</c>, with or without
    /// <c>RRULE:</c> in front, in any letter case.</summary>
    /// <exception cref="FormatException">The rule isn't an RRULE, or it has a part this class doesn't support, such as
    /// <c>FREQ=HOURLY</c> or <c>BYWEEKNO</c>. The message names the part.</exception>
    public static Recurrence Parse(string rule) => RecurrenceParser.Parse(rule);

    /// <summary>Lists the occurrences of a series that start in a range.</summary>
    /// <param name="start">When the series' first occurrence starts. Each occurrence keeps its wall time in
    /// <paramref name="zone"/>. A start the rule doesn't match isn't an occurrence itself. A start in an hour the
    /// clocks skip keeps its time on later days when it's written with the offset from before the gap, such as 2:30
    /// at -05:00 in New York, as <see cref="Split"/> writes it.</param>
    /// <param name="zone">The zone the series repeats in, such as America/New_York. On a day the clocks go forward, an
    /// occurrence in the skipped hour moves on by the gap, so 2:30 becomes 3:30; on a day they go back, one in the
    /// repeated hour is the first of the two.</param>
    /// <param name="from">The first instant of the range. Pass the range's start minus the event's length to include
    /// an occurrence that starts before the range and runs into it.</param>
    /// <param name="to">The instant just after the range, which is half-open.</param>
    /// <param name="exceptions">The occurrences removed or moved. A moved one is listed where it starts now, when that
    /// is in the range, and only while the rule still gives its original start.</param>
    /// <returns>The occurrences, in order of their starts.</returns>
    /// <exception cref="ArgumentException"><paramref name="to"/> is before <paramref name="from"/>.</exception>
    /// <exception cref="InvalidOperationException">The range holds more than <see cref="MaxOccurrences"/>
    /// occurrences.</exception>
    public IReadOnlyList<RecurrenceOccurrence> Occurrences(DateTimeOffset start, TimeZoneInfo zone, DateTimeOffset from,
        DateTimeOffset to, RecurrenceExceptions? exceptions = null)
    {
        ArgumentNullException.ThrowIfNull(zone);
        if (to < from)
        {
            throw new ArgumentException("The range ends before it starts.", nameof(to));
        }

        exceptions ??= RecurrenceExceptions.None;
        var excluded = exceptions.Excluded.ToHashSet();
        var changed = exceptions.Changed;
        // The walk also covers the original start of each occurrence moved into the range, to drop those the rule
        // no longer gives.
        var reaching = changed.Where(change => change.Value >= from && change.Value < to).Select(change => change.Key)
            .ToList();
        var first = reaching.Append(from).Min();
        var last = reaching.Where(key => key < DateTimeOffset.MaxValue).Select(key => key.AddTicks(1)).Append(to).Max();
        var occurrences = new List<RecurrenceOccurrence>();
        foreach (var (_, original) in Starts(start, zone, first, last))
        {
            if (excluded.Contains(original))
            {
                continue;
            }

            if (changed.TryGetValue(original, out var moved))
            {
                if (moved >= from && moved < to)
                {
                    Add(occurrences, new(moved, original));
                }
            }
            else if (original >= from && original < to)
            {
                Add(occurrences, new(original, original));
            }
        }

        occurrences.Sort((left, right) => left.Start.CompareTo(right.Start));
        return occurrences;
    }

    /// <summary>Splits a series at one of its occurrences, for a change to "this and following" events: the old
    /// series ends before it, and a new one starts at it, with the same rule. The old series ends with a
    /// <c>COUNT</c> when the rule has one, and otherwise with an <c>UNTIL</c> in UTC; the new one keeps the rule's
    /// <c>UNTIL</c> as it was given.</summary>
    /// <param name="start">When the series' first occurrence starts.</param>
    /// <param name="zone">The zone the series repeats in.</param>
    /// <param name="at">The occurrence to split at, by the start the rule gives it: its
    /// <see cref="RecurrenceOccurrence.OriginalStart"/>.</param>
    /// <param name="exceptions">The series' removed and moved occurrences, which are shared out between the
    /// two.</param>
    /// <exception cref="ArgumentException"><paramref name="at"/> isn't an occurrence of the series.</exception>
    public RecurrenceSplit Split(DateTimeOffset start, TimeZoneInfo zone, DateTimeOffset at,
        RecurrenceExceptions? exceptions = null)
    {
        ArgumentNullException.ThrowIfNull(zone);
        exceptions ??= RecurrenceExceptions.None;
        var earlier = 0;
        DateTimeOffset? last = null;
        foreach (var (wall, occurrence) in Starts(start, zone, DateTimeOffset.MinValue, at.AddTicks(1)))
        {
            if (occurrence < at)
            {
                earlier++;
                last = occurrence;
            }
            else
            {
                var before = last is null ? null
                    : WithEnd(Count is null ? null : earlier, Count is null ? WholeSecond(last.Value.UtcDateTime) : null);
                // The same instant at the rule's wall time, so a split where a gap moved an occurrence keeps the time.
                var followingStart = new DateTimeOffset(wall, wall - occurrence.UtcDateTime);
                return new(before, Share(exceptions, original => original < at), WithEnd(Count - earlier, Until),
                    followingStart, Share(exceptions, original => original >= at));
            }
        }

        throw new ArgumentException("The series has no occurrence that starts then.", nameof(at));
    }

    // Rounds up, since an UNTIL is written in whole seconds and would otherwise leave out an occurrence a fraction later.
    internal static DateTime WholeSecond(DateTime time) =>
        time.AddTicks((TimeSpan.TicksPerSecond - time.Ticks % TimeSpan.TicksPerSecond) % TimeSpan.TicksPerSecond);

    /// <summary>Writes the rule as an RRULE value, such as <c>FREQ=MONTHLY;BYDAY=-1FR</c>, which
    /// <see cref="Parse"/> reads back. Parts that are at their defaults, such as <c>INTERVAL=1</c>, are left
    /// out.</summary>
    public override string ToString()
    {
        var parts = new List<string> { "FREQ=" + Frequency.ToString().ToUpperInvariant() };
        if (Interval != 1)
        {
            parts.Add("INTERVAL=" + Interval.ToString(CultureInfo.InvariantCulture));
        }

        if (Count is { } count)
        {
            parts.Add("COUNT=" + count.ToString(CultureInfo.InvariantCulture));
        }

        if (Until is { } until)
        {
            var format = until.Kind == DateTimeKind.Utc ? "yyyyMMdd'T'HHmmss'Z'"
                : until.TimeOfDay == TimeSpan.Zero ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss";
            parts.Add("UNTIL=" + until.ToString(format, CultureInfo.InvariantCulture));
        }

        AddList(parts, "BYMONTH", ByMonth);
        AddList(parts, "BYMONTHDAY", ByMonthDay);
        AddList(parts, "BYDAY", ByDay);
        AddList(parts, "BYSETPOS", BySetPosition);
        if (WeekStart != DayOfWeek.Monday)
        {
            parts.Add("WKST=" + RecurrenceDay.Codes[(int)WeekStart]);
        }

        return string.Join(';', parts);
    }

    // Each occurrence's wall time and instant in [from, to). As in RFC 5545, COUNT counts removed ones too.
    private IEnumerable<(DateTime Wall, DateTimeOffset Instant)> Starts(DateTimeOffset start, TimeZoneInfo zone,
        DateTimeOffset from, DateTimeOffset to)
    {
        // A start in a gap, written with the offset from before it, keeps its own wall time.
        var startWall = WallTime.ToInstant(start.DateTime, zone) == start ? start.DateTime
            : TimeZoneInfo.ConvertTime(start, zone).DateTime;
        var time = TimeOnly.FromDateTime(startWall);
        // A zone's offset is under a day, so no occurrence in the range falls after the day after to's UTC date.
        var last = DateOnly.FromDateTime(to.UtcDateTime);
        last = last < DateOnly.MaxValue ? last.AddDays(1) : last;
        var made = 0;
        foreach (var date in new RecurrenceDates(this, DateOnly.FromDateTime(startWall)).Through(last))
        {
            if (made == Count)
            {
                yield break;
            }

            made++;
            var wall = date.ToDateTime(time);
            if (Until is { Kind: DateTimeKind.Unspecified } wallUntil && wall > wallUntil)
            {
                yield break;
            }

            // A wall time over a day before from's UTC time can't reach the range, so it needs no zone lookups.
            if (from.UtcDateTime - wall > TimeSpan.FromDays(1))
            {
                continue;
            }

            var instant = wall == startWall ? start : WallTime.ToInstant(wall, zone);
            var pastUntil = Until is { Kind: DateTimeKind.Utc } instantUntil && instant.UtcDateTime > instantUntil;
            if (pastUntil || instant >= to)
            {
                yield break;
            }

            if (instant >= from)
            {
                yield return (wall, instant);
            }
        }
    }

    private Recurrence WithEnd(int? count, DateTime? until) =>
        new(Frequency, Interval, count, until, ByDay, ByMonthDay, ByMonth, BySetPosition, WeekStart);

    private static RecurrenceExceptions Share(RecurrenceExceptions exceptions, Func<DateTimeOffset, bool> keeps) =>
        new()
        {
            Excluded = [.. exceptions.Excluded.Where(keeps)],
            Changed = exceptions.Changed.Where(change => keeps(change.Key)).ToDictionary(),
        };

    private static void AddList<T>(List<string> parts, string name, IReadOnlyList<T> values)
    {
        if (values.Count > 0)
        {
            var texts = values.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture));
            parts.Add(name + "=" + string.Join(',', texts));
        }
    }

    private static void Add(List<RecurrenceOccurrence> occurrences, RecurrenceOccurrence occurrence)
    {
        if (occurrences.Count == MaxOccurrences)
        {
            throw new InvalidOperationException(
                $"The range holds more than {MaxOccurrences} occurrences. Ask for a shorter range.");
        }

        occurrences.Add(occurrence);
    }
}
