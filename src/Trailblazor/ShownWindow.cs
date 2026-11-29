namespace Trailblazor;

// The items a list that draws only those near the view shows, as a virtualized tree or Kanban column does: the run the
// browser last asked for, those in view and a few either side, or the first ones until it asks, and each pinned item
// with its neighbors, so focus and the move keys always have an item to land on.
internal sealed class ShownWindow
{
    private int _start;
    private int _count = 40;

    // Whether the run changed, so the list draws again.
    public bool Move(int start, int count)
    {
        if (start == _start && count == _count)
        {
            return false;
        }

        (_start, _count) = (start, count);
        return true;
    }

    // The places of the items to draw out of total, in order; a pinned place below 0 is left out.
    public SortedSet<int> Shown(int total, IEnumerable<int> pinned)
    {
        var start = Math.Clamp(_start, 0, Math.Max(0, total - _count));
        var shown = new SortedSet<int>(Enumerable.Range(start, Math.Min(_count, total - start)));
        foreach (var index in pinned.Where(index => index >= 0))
        {
            shown.UnionWith(Enumerable.Range(index - 1, 3).Where(near => near >= 0 && near < total));
        }

        return shown;
    }
}
