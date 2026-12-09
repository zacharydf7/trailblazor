using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbMultiSlider</c>, found by its label.</summary>
public sealed class TbMultiSliderDriver : TbFieldDriver
{
    private readonly Func<IElement> _root;

    // Found by its root, since a slider with no values has no thumb.
    internal TbMultiSliderDriver(Func<IElement> root) : base(root) => _root = root;

    /// <summary>The values the field holds, one for each thumb, in the list's order.</summary>
    public IReadOnlyList<decimal> Values => [.. Thumbs().Select(SliderThumb.ValueOf)];

    /// <summary>Moves the thumb at <paramref name="index"/>, counting from 0, as dragging it does. A value between
    /// steps lands on the nearest step, and without <c>AllowCrossing</c> the thumb stops at the ones beside it. An
    /// index past the last thumb throws, and so does a static page or a disabled or read-only slider.</summary>
    public async Task MoveAsync(int index, decimal value)
    {
        var count = Thumbs().Count;
        if (index < 0 || index >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"The index must be below the slider's thumb count, {count}.");
        }

        await SliderThumb.MoveAsync(() => Thumbs()[index], value);
    }

    private List<IElement> Thumbs() => [.. _root().QuerySelectorAll("input[type=range][data-part=thumb]")];
}
