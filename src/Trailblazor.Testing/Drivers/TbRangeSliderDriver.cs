using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbRangeSlider</c>, found by its label.</summary>
public sealed class TbRangeSliderDriver : TbFieldDriver
{
    private readonly Func<IElement> _start;

    internal TbRangeSliderDriver(Func<IElement> start) : base(start) => _start = start;

    /// <summary>The start and end the field holds.</summary>
    public (decimal Start, decimal End) Range => (SliderThumb.ValueOf(_start()), SliderThumb.ValueOf(End()));

    /// <summary>Moves both thumbs, as dragging each does, landing each on the nearest step between the slider's
    /// minimum and maximum. The thumbs can't pass each other, so the end moves first when the new start lands past the
    /// old end. A start after the end throws, and so does a static page or a disabled or read-only slider.</summary>
    public async Task SetAsync(decimal start, decimal end)
    {
        if (start > end)
        {
            throw new ArgumentOutOfRangeException(nameof(start), start, $"The start can't be after the end, {end}.");
        }

        if (SliderThumb.Snap(_start(), start) > Range.End)
        {
            await SliderThumb.MoveAsync(End, end);
            await SliderThumb.MoveAsync(_start, start);
            return;
        }

        await SliderThumb.MoveAsync(_start, start);
        await SliderThumb.MoveAsync(End, end);
    }

    private IElement End() => _start().Closest(".tb-slider--range")!.QuerySelector("[data-part=end-thumb]")!;
}
