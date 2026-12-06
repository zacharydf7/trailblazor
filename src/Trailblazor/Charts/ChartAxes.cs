namespace Trailblazor;

// The axes written inside a chart. They aren't generic, so they find their chart through this, not the chart itself.
internal sealed class ChartAxes(Action changed)
{
    public TbXAxis? X { get; private set; }

    public TbYAxis? Y { get; private set; }

    // The second value axis, on the side opposite the first.
    public TbYAxis? Opposite { get; private set; }

    public void Set(TbXAxis axis)
    {
        X = axis;
        changed();
    }

    // An axis that changes sides leaves the one it was on.
    public void Set(TbYAxis axis)
    {
        if (axis.Opposite)
        {
            (Opposite, Y) = (axis, Y == axis ? null : Y);
        }
        else
        {
            (Y, Opposite) = (axis, Opposite == axis ? null : Opposite);
        }

        changed();
    }

    public void Remove(TbXAxis axis)
    {
        if (X == axis)
        {
            X = null;
            changed();
        }
    }

    public void Remove(TbYAxis axis)
    {
        if (Y == axis || Opposite == axis)
        {
            (Y, Opposite) = (Y == axis ? null : Y, Opposite == axis ? null : Opposite);
            changed();
        }
    }
}
