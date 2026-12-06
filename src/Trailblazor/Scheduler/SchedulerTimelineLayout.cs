namespace Trailblazor;

// Where a timeline's events go: each in its resource's row, as a bar from where its start falls on the time axis to
// where its end does. Timed events are placed by wall time in the zone; all-day events cover their dates as written.
// Bars in a row stack in lanes, and one in a lane past the rows a resource shows is hidden, counted in each slot it
// covers for that slot's "+N more".
internal static class SchedulerTimelineLayout
{
    public static TimelinePlacement<TEvent> Place<TEvent>(IEnumerable<TEvent> items, TimeAxis axis, int rows,
        Func<TEvent, int> resourceOf, Func<TEvent, DateTimeOffset> start, Func<TEvent, DateTimeOffset> end,
        Func<TEvent, bool>? allDay)
    {
        var bars = new List<TimelineEvent<TEvent>>();
        foreach (var item in items)
        {
            var resource = resourceOf(item);
            if (resource < 0)
            {
                continue;
            }

            double from;
            double to;
            if (allDay?.Invoke(item) == true)
            {
                var (first, last) = SchedulerLayout.Dates(start(item).DateTime, end(item).DateTime);
                if (last < first)
                {
                    continue;
                }

                (from, to) = (axis.SlotOf(first.ToDateTime(TimeOnly.MinValue)),
                    axis.SlotOf(last.AddDays(1).ToDateTime(TimeOnly.MinValue)));
            }
            else
            {
                (from, to) = (axis.SlotOf(start(item)), axis.SlotOf(end(item)));
            }

            // A bar shorter than half a slot, or none at all, still shows at half a slot so it can be read.
            to = Math.Max(to, from + 0.5);
            if (to <= 0 || from >= axis.Slots)
            {
                continue;
            }

            bars.Add(new(item, resource, Math.Max(from, 0), Math.Min(to, axis.Slots), 0, from < 0, to > axis.Slots));
        }

        var laned = new List<TimelineEvent<TEvent>>(bars.Count);
        var hidden = new Dictionary<(int Row, int Slot), int>();
        foreach (var row in bars.GroupBy(bar => bar.Row))
        {
            var lanes = LaneLayout.Assign(row, bar => Ticks(bar.From), bar => Ticks(bar.To));
            laned.AddRange(lanes.Select(each => each.Item with { Lane = each.Lane }));
            foreach (var (slot, count) in LaneLayout.Hidden(lanes, rows, bar => (long)Math.Floor(bar.From),
                bar => (long)Math.Ceiling(bar.To) - 1))
            {
                hidden[(row.Key, (int)slot)] = count;
            }
        }

        return new(laned.ToLookup(bar => bar.Row), hidden);
    }

    // Slots as whole numbers for the lane layout, finely enough that bars a minute apart stay apart.
    private static long Ticks(double slot) => (long)Math.Round(slot * 1_000_000);
}

// Each resource row's bars, and how many are hidden in each row's slots.
internal sealed record TimelinePlacement<TEvent>(ILookup<int, TimelineEvent<TEvent>> Rows,
    IReadOnlyDictionary<(int Row, int Slot), int> Hidden);

// An event's bar in a resource's row, from From to To in slots along the axis, cut to the axis, in its lane. Continues
// and GoesOn say it began before the axis or ends after it.
internal sealed record TimelineEvent<TEvent>(TEvent Item, int Row, double From, double To, int Lane, bool Continues,
    bool GoesOn);
