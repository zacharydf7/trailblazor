namespace Trailblazor;

// The run of rows or columns to draw along one axis of a long scrolling area: those in view and some more either side,
// kept while the view stays inside it, so a short scroll draws nothing new. It knows nothing of what the rows or
// columns hold, so a Gantt chart could share it too.
internal readonly record struct AxisWindow(int First, int Last)
{
    public static AxisWindow Empty { get; } = new(0, -1);

    public int Count => Math.Max(0, Last - First + 1);

    // The window for a view from first to last among count items: this one while it still holds the whole view, or
    // else the view with overscan more either side, both held within the items.
    public AxisWindow Follow(int first, int last, int count, int overscan)
    {
        if (count <= 0)
        {
            return Empty;
        }

        first = Math.Clamp(first, 0, count - 1);
        last = Math.Clamp(last, first, count - 1);
        return First <= first && last <= Last && Last < count ? this
            : new(Math.Max(0, first - overscan), Math.Min(count - 1, last + overscan));
    }
}
