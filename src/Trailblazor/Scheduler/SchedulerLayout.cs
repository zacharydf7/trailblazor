namespace Trailblazor;

// Where a scheduler's events go. Timed events are placed by wall time in the zone, one piece per day they cross, in the
// slot where each piece starts; events in a repeated hour share its rows, so their lanes put them side by side.
// All-day events are dates as written, never converted, and lie across the day columns they cover.
internal static class SchedulerLayout
{
    public static SchedulerPlacement<TEvent> Place<TEvent>(IEnumerable<TEvent> items, IReadOnlyList<DateOnly> days,
        TimeZoneInfo zone, TimeSpan slot, Func<TEvent, DateTimeOffset> start, Func<TEvent, DateTimeOffset> end,
        Func<TEvent, bool>? allDay)
    {
        var pieces = new List<Piece<TEvent>>();
        var bars = new List<(TEvent Item, int First, int Last)>();
        foreach (var item in items)
        {
            if (allDay?.Invoke(item) == true)
            {
                if (Covered(start(item), end(item), days) is { } covered)
                {
                    bars.Add((item, covered.First, covered.Last));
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
                    pieces.Add(new(item, day, pieceStart - midnight, (shownEnd > next ? next : shownEnd) - midnight,
                        from < midnight, to > next));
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

    // The first and last shown day an all-day event covers. An end at midnight after its start ends the day before,
    // as an iCalendar date's exclusive end does.
    private static (int First, int Last)? Covered(DateTimeOffset start, DateTimeOffset end,
        IReadOnlyList<DateOnly> days)
    {
        var first = DateOnly.FromDateTime(start.DateTime);
        var last = DateOnly.FromDateTime(end.DateTime);
        if (end.TimeOfDay == TimeSpan.Zero && last > first)
        {
            last = last.AddDays(-1);
        }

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

// A timed event's piece on one day: the slot it starts in, how far into that slot and for how many slots, as
// fractions, and its lanes. Continues and GoesOn say it began on an earlier day or ends on a later one.
internal sealed record TimedEvent<TEvent>(TEvent Item, int Day, int Slot, double Offset, double Span, int Lane,
    int Width, int Lanes, bool Continues, bool GoesOn);

// An all-day event lying across Days columns from the shown day First, in its lane of the all-day row.
internal sealed record AllDayEvent<TEvent>(TEvent Item, int First, int Days, int Lane);
