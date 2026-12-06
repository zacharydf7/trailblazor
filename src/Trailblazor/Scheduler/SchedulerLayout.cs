namespace Trailblazor;

// Where a scheduler's events go. Timed events are placed by wall time in the zone, one piece per day they cross, in the
// slot where each piece starts; events in a repeated hour share its rows, so their lanes put them side by side.
// All-day events are dates as written, never converted, and lie across the day columns they cover. With resource
// columns, each day has a column per resource, an event goes in its resource's columns, and an all-day event lies
// across one column a day, since its resource's columns aren't side by side.
internal static class SchedulerLayout
{
    public static SchedulerPlacement<TEvent> Place<TEvent>(IEnumerable<TEvent> items, IReadOnlyList<DateOnly> days,
        TimeZoneInfo zone, TimeSpan slot, Func<TEvent, DateTimeOffset> start, Func<TEvent, DateTimeOffset> end,
        Func<TEvent, bool>? allDay, Func<TEvent, int>? resourceOf = null, int resources = 1)
    {
        var pieces = new List<Piece<TEvent>>();
        var bars = new List<(TEvent Item, int First, int Last)>();
        foreach (var item in items)
        {
            var resource = resourceOf?.Invoke(item) ?? 0;
            if (resource < 0)
            {
                continue;
            }

            if (allDay?.Invoke(item) == true)
            {
                if (Covered(start(item).DateTime, end(item).DateTime, days) is { } covered)
                {
                    bars.AddRange(resources == 1 ? [(item, covered.First, covered.Last)]
                        : Enumerable.Range(covered.First, covered.Last - covered.First + 1)
                            .Select(day => (item, day * resources + resource, day * resources + resource)));
                }

                continue;
            }

            var from = TimeZoneInfo.ConvertTime(start(item), zone).DateTime;
            var to = TimeZoneInfo.ConvertTime(end(item), zone).DateTime;
            for (var day = 0; day < days.Count; day++)
            {
                var midnight = days[day].ToDateTime(TimeOnly.MinValue);
                var next = midnight.AddDays(1);
                var pieceStart = from > midnight ? from : midnight;
                var pieceEnd = to < next ? to : next;
                // A piece shorter than half a slot, or none at all, still shows at half a slot so it can be read.
                if (pieceStart < next && (pieceEnd > pieceStart || from == pieceStart))
                {
                    var shownEnd = pieceEnd - pieceStart < slot / 2 ? pieceStart + slot / 2 : pieceEnd;
                    pieces.Add(new(item, day * resources + resource, pieceStart - midnight,
                        (shownEnd > next ? next : shownEnd) - midnight, from < midnight, to > next));
                }
            }
        }

        var timed = pieces.GroupBy(piece => piece.Day)
            .SelectMany(group => LaneLayout.Assign(group, piece => piece.From.Ticks, piece => piece.To.Ticks))
            .Select(laned => Timed(laned, slot)).ToList();
        var lanes = LaneLayout.Assign(bars, bar => bar.First, bar => bar.Last + 1);
        var spans = lanes.Select(laned => new AllDayEvent<TEvent>(laned.Item.Item, laned.Item.First,
            laned.Item.Last - laned.Item.First + 1, laned.Lane)).ToList();
        return new(timed, spans, spans.Count == 0 ? 0 : spans.Max(span => span.Lane) + 1);
    }

    // Where a month's events go: each one lies across the days it covers in each week, as a bar in the first lane free
    // all that way. Bars that start on a day take lanes longest first, then all-day events, then the others by start;
    // a day's "+N more" list goes all-day events first, then by start. A bar in a lane past the rows a day shows is
    // hidden, and the days it covers list it behind "+N more".
    public static MonthPlacement<TEvent> PlaceMonth<TEvent>(IEnumerable<TEvent> items, IReadOnlyList<DateOnly> days,
        TimeZoneInfo zone, int rows, Func<TEvent, DateTimeOffset> start, Func<TEvent, DateTimeOffset> end,
        Func<TEvent, bool>? allDay)
    {
        var spans = Spans(items, days, zone, start, end, allDay);
        var bars = new List<MonthEvent<TEvent>>();
        var listed = days.Select(_ => new List<(int Order, MonthEntry<TEvent> Entry)>()).ToList();
        for (var weekStart = 0; weekStart < days.Count; weekStart += 7)
        {
            var weekEnd = weekStart + 6;
            var pieces = spans.Select((span, order) => (Span: span, Order: order))
                .Where(each => each.Span.First <= weekEnd && each.Span.Last >= weekStart)
                .Select(each => (each.Order, each.Span.Item, First: Math.Max(each.Span.First, weekStart),
                    Last: Math.Min(each.Span.Last, weekEnd), Continues: each.Span.First < weekStart,
                    GoesOn: each.Span.Last > weekEnd));
            foreach (var laned in LaneLayout.Assign(pieces, piece => piece.First, piece => piece.Last + 1))
            {
                var piece = laned.Item;
                var shown = laned.Lane < rows;
                if (shown)
                {
                    bars.Add(new(piece.Item, piece.First, piece.Last - piece.First + 1, laned.Lane, piece.Continues,
                        piece.GoesOn));
                }

                for (var day = piece.First; day <= piece.Last; day++)
                {
                    listed[day].Add((piece.Order,
                        new(piece.Item, !shown, !shown && !piece.Continues && day == piece.First)));
                }
            }
        }

        return new(bars, [.. listed.Select(day => (IReadOnlyList<MonthEntry<TEvent>>)
            [.. day.OrderBy(each => each.Order).Select(each => each.Entry)])]);
    }

    // Each shown day's events for the agenda, all-day events first, then by start. An event over several days is
    // listed on each, and a repeat after its first shown day says so.
    public static IReadOnlyList<IReadOnlyList<AgendaEntry<TEvent>>> PlaceAgenda<TEvent>(IEnumerable<TEvent> items,
        IReadOnlyList<DateOnly> days, TimeZoneInfo zone, Func<TEvent, DateTimeOffset> start,
        Func<TEvent, DateTimeOffset> end, Func<TEvent, bool>? allDay)
    {
        var spans = Spans(items, days, zone, start, end, allDay);
        return [.. Enumerable.Range(0, days.Count).Select(day => (IReadOnlyList<AgendaEntry<TEvent>>)
            [.. spans.Where(span => span.First <= day && span.Last >= day)
                .Select(span => new AgendaEntry<TEvent>(span.Item, day > span.First))])];
    }

    // The shown days each event covers, all-day events first, then by start. All-day events are dates as written;
    // the others are wall times in the zone.
    private static List<(TEvent Item, int First, int Last)> Spans<TEvent>(IEnumerable<TEvent> items,
        IReadOnlyList<DateOnly> days, TimeZoneInfo zone, Func<TEvent, DateTimeOffset> start,
        Func<TEvent, DateTimeOffset> end, Func<TEvent, bool>? allDay)
    {
        var spans = new List<(TEvent Item, int First, int Last)>();
        foreach (var item in items.OrderBy(item => allDay?.Invoke(item) == true ? 0 : 1).ThenBy(start))
        {
            var (from, to) = allDay?.Invoke(item) == true ? (start(item).DateTime, end(item).DateTime)
                : (TimeZoneInfo.ConvertTime(start(item), zone).DateTime,
                    TimeZoneInfo.ConvertTime(end(item), zone).DateTime);
            if (Covered(from, to, days) is { } covered)
            {
                spans.Add((item, covered.First, covered.Last));
            }
        }

        return spans;
    }

    // The first and last day of an event from its start and end as dates and times. An end at midnight after its start
    // ends the day before, as an iCalendar date's exclusive end does; an end before the start leaves no days.
    public static (DateOnly First, DateOnly Last) Dates(DateTime start, DateTime end)
    {
        var first = DateOnly.FromDateTime(start);
        var last = DateOnly.FromDateTime(end);
        return (first, end.TimeOfDay == TimeSpan.Zero && last > first ? last.AddDays(-1) : last);
    }

    // The first and last shown day of an event from its start and end as dates and times.
    private static (int First, int Last)? Covered(DateTime start, DateTime end, IReadOnlyList<DateOnly> days)
    {
        var (first, last) = Dates(start, end);
        var shown = Enumerable.Range(0, days.Count).Where(day => days[day] >= first && days[day] <= last).ToList();
        return shown.Count == 0 ? null : (shown[0], shown[^1]);
    }

    private static TimedEvent<TEvent> Timed<TEvent>(Laned<Piece<TEvent>> laned, TimeSpan slot)
    {
        var piece = laned.Item;
        var index = (int)(piece.From.Ticks / slot.Ticks);
        return new(piece.Item, piece.Day, index, (piece.From - index * slot) / slot, (piece.To - piece.From) / slot,
            laned.Lane, laned.Width, laned.Lanes, piece.Continues, piece.GoesOn);
    }

    private sealed record Piece<TEvent>(TEvent Item, int Day, TimeSpan From, TimeSpan To, bool Continues,
        bool GoesOn);
}

internal sealed record SchedulerPlacement<TEvent>(IReadOnlyList<TimedEvent<TEvent>> Timed,
    IReadOnlyList<AllDayEvent<TEvent>> AllDay, int AllDayLanes);

// A timed event's piece on one day: its column, which is the day's unless the days have resource columns, the slot it
// starts in, how far into that slot and for how many slots, as fractions, and its lanes. Continues and GoesOn say it
// began on an earlier day or ends on a later one.
internal sealed record TimedEvent<TEvent>(TEvent Item, int Day, int Slot, double Offset, double Span, int Lane,
    int Width, int Lanes, bool Continues, bool GoesOn);

// An all-day event lying across Days columns from the column First, in its lane of the all-day row.
internal sealed record AllDayEvent<TEvent>(TEvent Item, int First, int Days, int Lane);

// The bars a month shows, and each shown day's events in order, for its "+N more" list.
internal sealed record MonthPlacement<TEvent>(IReadOnlyList<MonthEvent<TEvent>> Bars,
    IReadOnlyList<IReadOnlyList<MonthEntry<TEvent>>> Days);

// An event's bar in one week of a month, across Days days from the shown day First, in its lane. Continues and GoesOn
// say it began in an earlier week or ends in a later one.
internal sealed record MonthEvent<TEvent>(TEvent Item, int First, int Days, int Lane, bool Continues, bool GoesOn);

// An event on one day of a month. Hidden says its bar is past the rows a day shows; Starts marks the one entry that
// stands for a hidden event, on the first day of its bar.
internal sealed record MonthEntry<TEvent>(TEvent Item, bool Hidden, bool Starts);

// An event on one day of the agenda. Repeat says the agenda listed it on an earlier day.
internal sealed record AgendaEntry<TEvent>(TEvent Item, bool Repeat);
