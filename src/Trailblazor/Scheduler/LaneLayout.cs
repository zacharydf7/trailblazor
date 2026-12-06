namespace Trailblazor;

// Lays out spans that may overlap, such as events in a day or bars in a row, side by side: sorted by start, grouped
// into clusters that overlap directly or through others, each given the first free lane of its cluster, then widened
// into the free lanes after it. It knows nothing of time, so the scheduler's columns and a row's stacked bars share it.
internal static class LaneLayout
{
    public static IReadOnlyList<Laned<T>> Assign<T>(IEnumerable<T> items, Func<T, long> start, Func<T, long> end)
    {
        var placed = new List<Laned<T>>();
        var cluster = new List<(T Item, long Start, long End, int Lane)>();
        var laneEnds = new List<long>();
        var clusterEnd = long.MinValue;
        foreach (var item in items.OrderBy(start).ThenByDescending(end))
        {
            var (from, to) = (start(item), end(item));
            if (from >= clusterEnd && cluster.Count > 0)
            {
                Flush(cluster, laneEnds.Count, placed);
                cluster.Clear();
                laneEnds.Clear();
            }

            var lane = laneEnds.FindIndex(laneEnd => laneEnd <= from);
            if (lane < 0)
            {
                lane = laneEnds.Count;
                laneEnds.Add(to);
            }
            else
            {
                laneEnds[lane] = to;
            }

            cluster.Add((item, from, to, lane));
            clusterEnd = Math.Max(clusterEnd, to);
        }

        Flush(cluster, laneEnds.Count, placed);
        return placed;
    }

    // How many items lie in lanes past the first rows over each unit, from the first to the last unit each covers, for
    // the "+N more" that a stack showing only rows lanes puts where items are hidden.
    public static Dictionary<long, int> Hidden<T>(IEnumerable<Laned<T>> laned, int rows, Func<T, long> first,
        Func<T, long> last)
    {
        var hidden = new Dictionary<long, int>();
        foreach (var item in laned.Where(item => item.Lane >= rows).Select(item => item.Item))
        {
            for (var unit = first(item); unit <= last(item); unit++)
            {
                hidden[unit] = hidden.GetValueOrDefault(unit) + 1;
            }
        }

        return hidden;
    }

    private static void Flush<T>(List<(T Item, long Start, long End, int Lane)> cluster, int lanes,
        List<Laned<T>> placed)
    {
        foreach (var (item, from, to, lane) in cluster)
        {
            var width = 1;
            while (lane + width < lanes
                && !cluster.Any(other => other.Lane == lane + width && other.Start < to && from < other.End))
            {
                width++;
            }

            placed.Add(new(item, lane, width, lanes));
        }
    }
}

// An item's lane, how many lanes it spans, counting its own, and how many lanes its cluster has.
internal readonly record struct Laned<T>(T Item, int Lane, int Width, int Lanes);
