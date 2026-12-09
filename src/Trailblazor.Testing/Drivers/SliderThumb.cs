using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Testing;

internal static class SliderThumb
{
    internal static decimal ValueOf(IElement input) =>
        decimal.Parse(input.GetAttribute("data-value")!, CultureInfo.InvariantCulture);

    // Input then change, as a drag and its release do; the input event re-renders the thumb, so it's found again.
    internal static async Task MoveAsync(Func<IElement> find, decimal value)
    {
        var input = find();
        Choices.ThrowIfLocked(input);
        var text = Snap(input, value).ToString("0.############################", CultureInfo.InvariantCulture);
        await input.InputAsync(new ChangeEventArgs { Value = text });
        await find().ChangeAsync(new ChangeEventArgs { Value = text });
    }

    // A browser puts a range input's value on the step nearest it, counted from the minimum, within the range.
    internal static decimal Snap(IElement input, decimal value)
    {
        var (min, max, step) = (Attribute(input, "min"), Attribute(input, "max"), Attribute(input, "step"));
        var steps = Math.Floor((Math.Clamp(value, min, max) - min) / step + 0.5m);
        return min + Math.Min(steps, Math.Floor((max - min) / step)) * step;
    }

    private static decimal Attribute(IElement input, string name) =>
        decimal.Parse(input.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
