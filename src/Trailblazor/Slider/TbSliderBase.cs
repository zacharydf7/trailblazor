using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>What <see cref="TbSlider{TValue}"/>, <see cref="TbRangeSlider{TValue}"/> and
/// <see cref="TbMultiSlider{TValue}"/> share: a track between
/// <see cref="Min"/> and <see cref="Max"/> with native range inputs as its thumbs.</summary>
public abstract partial class TbSliderBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TValue>
    : TbFieldBase<TValue>
{
    /// <summary>
    /// The size of the thumb, the track and the text. Defaults to <see cref="Trailblazor.Size.Medium"/>.
    /// </summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>The lowest value. Defaults to 0.</summary>
    [Parameter]
    public decimal Min { get; set; }

    /// <summary>The highest value. Defaults to 100. When it equals <see cref="Min"/>, as when both limits come from data
    /// whose items all share one value, the slider shows that value and is disabled.</summary>
    [Parameter]
    public decimal Max { get; set; } = 100;

    /// <summary>How far one arrow key press moves a thumb. Defaults to 1.</summary>
    [Parameter]
    public decimal Step { get; set; } = 1;

    /// <summary>Shows each thumb's value above it, or before it on a vertical slider.</summary>
    [Parameter]
    public bool ShowValue { get; set; }

    /// <summary>Tick marks under the track, or beside a vertical one, with optional labels.</summary>
    [Parameter]
    public IReadOnlyList<SliderMark>? Marks { get; set; }

    /// <summary>Runs the track up from <see cref="Min"/> at the bottom. Up and Right raise the value, and right-to-left
    /// text doesn't flip the direction. The <c>--tb-slider-length</c> token sets how tall it is, 12rem by default.
    /// </summary>
    [Parameter]
    public bool Vertical { get; set; }

    /// <summary>Raised once the user lets go of a thumb, or finishes moving it with the keyboard, with the value it
    /// settled on; <c>ValueChanged</c> is raised as the thumb moves.</summary>
    [Parameter]
    public EventCallback<TValue> OnValueCommitted { get; set; }

    /// <summary>Extra CSS classes for the field's inner parts.</summary>
    [Parameter]
    public ChoiceClasses? Classes { get; set; }

    // The number type each thumb holds.
    private protected abstract Type NumberType { get; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!NumberTypes.IsNumber(NumberType))
        {
            throw new InvalidOperationException($"{NameInErrors(Label ?? AriaLabel)} needs a number type, not "
                + $"{NumberType.Name}.");
        }

        var (lowest, highest) = NumberTypes.Limits(NumberType);
        if (Min > Max || Step <= 0 || Min < lowest || Max > highest)
        {
            throw new InvalidOperationException($"{LimitsInErrors()}; {nameof(Min)} can't be above {nameof(Max)}, "
                + $"both have to fit in {NumberType.Name}, and {nameof(Step)} has to be more than 0.");
        }

        // A whole number type can't hold a fractional step, which would round back and leave the thumb stuck.
        if (NumberTypes.IsWhole(NumberType) && (Min % 1 != 0 || Max % 1 != 0 || Step % 1 != 0))
        {
            throw new InvalidOperationException(
                $"{LimitsInErrors()}; for {NumberType.Name}, all three have to be whole numbers.");
        }
    }

    private string LimitsInErrors() => string.Create(CultureInfo.InvariantCulture,
        $"{NameInErrors(Label ?? AriaLabel)} has a {nameof(Min)} of {Min}, a {nameof(Max)} of {Max} and a "
        + $"{nameof(Step)} of {Step}");

    // Where a number sits along the track, from 0 at the start to 1 at the end.
    private protected double Fraction(decimal number) =>
        Min == Max ? 0 : (double)((Math.Clamp(number, Min, Max) - Min) / (Max - Min));

    private protected string? Orientation => Vertical ? "vertical" : null;

    // A class that tells a kind of slider from the others drawn the same way, such as a multi slider from a range.
    private protected virtual string? KindClass => null;

    // A track with only one value leaves nothing to choose, so the thumb can't move.
    private protected override bool CantChange => Disabled || Min == Max;

    private protected decimal? ToNumber(object? value) => value is null ? null : NumberTypes.ToDecimal(value);

    private protected object ToValue(decimal number) =>
        Convert.ChangeType(Math.Clamp(number, Min, Max), NumberType, CultureInfo.InvariantCulture);

    // A range input always holds its value with a period, whatever the user's culture.
    private protected static string Invariant(decimal number) => number.ToString(CultureInfo.InvariantCulture);

    // What people see and hear, written as in their culture.
    private protected static string Shown(decimal number) => number.ToString(CultureInfo.CurrentCulture);

    // Tests wait for data-ready before moving a thumb, since a prerendered slider is replaced and loses the move;
    // data-static tells them not to wait.
    private protected string? StaticMark => AssignedRenderMode is null && !RendererInfo.IsInteractive ? "" : null;

    private protected string? ReadyMark => RendererInfo.IsInteractive ? "" : null;

    private protected static decimal? Parse(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null;

    // Bound to each thumb's change event, which the browser fires once the user lets go; it counts once
    // OnValueCommitted has run.
    private protected async Task CommitAsync()
    {
        if (ReadOnly)
        {
            return;
        }

        CommitEdit();
        try
        {
            await OnValueCommitted.InvokeAsync(Value!);
        }
        finally
        {
            CountCommit();
        }
    }
}
