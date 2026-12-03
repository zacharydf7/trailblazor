namespace Trailblazor.Spikes.Client.Scheduler;

public sealed class SpikeEvent(int id, int resource, DateTime start, DateTime end)
{
    public int Id { get; } = id;

    public int Resource { get; } = resource;

    public DateTime Start { get; set; } = start;

    public DateTime End { get; set; } = end;

    public string Title => $"Trail work {Id}";

    // Seeded, so every run measures the same events: starts on any of the seven days from 7:00 to 18:45, on 15-minute
    // steps.
    public static List<SpikeEvent> Week(int count, DateTime monday)
    {
        var random = new Random(828);
        return [.. Enumerable.Range(0, count).Select(id =>
        {
            var start = monday.AddDays(random.Next(7)).AddHours(7).AddMinutes(15 * random.Next(48));
            return new SpikeEvent(id, 0, start, start.AddMinutes(30 + 15 * random.Next(11)));
        })];
    }

    // Events of 2 to 30 hours across a month, spread over the resources.
    public static List<SpikeEvent> Month(int resources, int count, DateTime first)
    {
        var random = new Random(201);
        var days = DateTime.DaysInMonth(first.Year, first.Month);
        return [.. Enumerable.Range(0, count).Select(id =>
        {
            var start = first.AddDays(random.Next(days)).AddHours(random.Next(24));
            return new SpikeEvent(id, random.Next(resources), start, start.AddHours(2 + random.Next(29)));
        })];
    }
}

// An event placed in the cell where it starts: its offset into the cell and its length, both in cell units, and its
// lane among the events it overlaps.
public readonly record struct PlacedEvent(SpikeEvent Event, double Offset, double Span, int Lane, int Lanes);

public static class Lanes
{
    // Overlapping events share a cluster; each takes the first lane free at its start, and the cluster's lane count
    // sets every member's width.
    public static List<(SpikeEvent Event, int Lane, int Lanes)> Assign(IEnumerable<SpikeEvent> events)
    {
        var placed = new List<(SpikeEvent Event, int Lane, int Lanes)>();
        var cluster = new List<(SpikeEvent Event, int Lane)>();
        var laneEnds = new List<DateTime>();
        var clusterEnd = DateTime.MinValue;
        foreach (var item in events.OrderBy(e => e.Start).ThenBy(e => e.Id))
        {
            if (item.Start >= clusterEnd && cluster.Count > 0)
            {
                placed.AddRange(cluster.Select(c => (c.Event, c.Lane, laneEnds.Count)));
                cluster.Clear();
                laneEnds.Clear();
            }

            var lane = laneEnds.FindIndex(end => end <= item.Start);
            if (lane < 0)
            {
                lane = laneEnds.Count;
                laneEnds.Add(item.End);
            }
            else
            {
                laneEnds[lane] = item.End;
            }

            cluster.Add((item, lane));
            clusterEnd = item.End > clusterEnd ? item.End : clusterEnd;
        }

        placed.AddRange(cluster.Select(c => (c.Event, c.Lane, laneEnds.Count)));
        return placed;
    }
}
