using AngleSharp.Dom;

namespace Trailblazor.Testing;

/// <summary>A <c>TbSlider</c>, found by its label.</summary>
public sealed class TbSliderDriver : TbFieldDriver
{
    private readonly Func<IElement> _find;

    internal TbSliderDriver(Func<IElement> find) : base(find) => _find = find;

    /// <summary>The value the field holds.</summary>
    public decimal Value => SliderThumb.ValueOf(_find());

    /// <summary>Moves the slider to this value, as dragging its thumb does. A value between steps lands on the nearest
    /// step, and one past an end on that end, as in a browser. On a static page the slider is a native one that posts
    /// with its form, so this throws, as it does for a disabled or read-only slider.</summary>
    public Task SetAsync(decimal value) => SliderThumb.MoveAsync(_find, value);
}
