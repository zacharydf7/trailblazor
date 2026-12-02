namespace Trailblazor;

// The arithmetic of stepping a field with its arrow keys or buttons, which the number and duration fields share.
internal static class Steps
{
    // From a value off the step, the first step lands on a whole number of steps from origin, as a number box's own
    // arrows do. A large step smaller than the step moves by its own size: landing on the step first would move the
    // value back.
    public static decimal Take(decimal from, int direction, decimal size, decimal step, decimal origin) =>
        size < step ? from + direction * size : Next(from, direction, step, origin) + direction * (size - step);

    // Remainders and only the first step, since a step count, a later step or the distance from origin can overflow.
    private static decimal Next(decimal value, int direction, decimal step, decimal origin)
    {
        var off = (value % step - origin % step) % step;
        if (off == 0)
        {
            return value + direction * step;
        }

        var next = direction > 0 ? value - off + (off > 0 ? step : 0) : value - off - (off < 0 ? step : 0);
        // A step needs no more places than the step and origin have, so 1.5 goes to 2, not to 2.0.
        return decimal.Round(next, Math.Max(step.Scale, origin.Scale));
    }
}
