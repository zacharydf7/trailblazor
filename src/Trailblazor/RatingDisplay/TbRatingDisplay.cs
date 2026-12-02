using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Trailblazor;

/// <summary>A row of stars that shows a rating, such as an average of 4.3 out of 5, filling the last star partly. It
/// is one image for screen readers, named "Rated 4.3 out of 5", and can't be focused or changed; to let people choose
/// a rating, use <see cref="TbRating"/>.</summary>
public partial class TbRatingDisplay
{
    /// <summary>The rating to show, from 0 to <see cref="Max"/>, rounded to the nearest tenth with halves rounded up,
    /// so 4.25 shows as 4.3. A value below 0 or NaN shows as 0, and one above <see cref="Max"/> as
    /// <see cref="Max"/>.</summary>
    [Parameter]
    public double Value { get; set; }

    /// <summary>How many stars there are, from 1. Defaults to 5.</summary>
    [Parameter]
    public int Max { get; set; } = 5;

    /// <summary>The shape of each star, an SVG icon, since the unfilled part is its outline; a font or class icon
    /// throws. Defaults to a star.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>The color of the filled stars, as on <see cref="TbRating"/>. Defaults to
    /// <see cref="Trailblazor.Tone.Warning"/>, a gold that turns darker on a light page so the stars keep 3:1 contrast
    /// with the background.</summary>
    [Parameter]
    public Tone Tone { get; set; } = Tone.Warning;

    /// <summary>How big the stars are, as on <see cref="TbRating"/>. Defaults to
    /// <see cref="Trailblazor.Size.Medium"/>.</summary>
    [Parameter]
    public Size Size { get; set; } = Size.Medium;

    /// <summary>Shows the rounded value with one decimal after the stars, as in 4.3 or 4.0. Screen readers don't
    /// hear it, since the image's name says it.</summary>
    [Parameter]
    public bool ShowValue { get; set; }

    /// <summary>Content after the stars and the shown value, such as "(128 reviews)" or a link to the reviews.
    /// Screen readers read it after the image.</summary>
    [Parameter]
    public RenderFragment? End { get; set; }

    /// <summary>What screen readers hear for the stars, given the value rounded to a tenth, such as
    /// <c>value =&gt; $"Difficulty {value} out of 4"</c>. Defaults to the app's text for
    /// <see cref="TbStrings.RatingDisplayRated"/>, "Rated 4.3 out of 5" in English.</summary>
    [Parameter]
    public Func<double, string>? ImageLabel { get; set; }

    /// <summary>A label this rating display's use is counted under, such as <c>"trail-rating"</c>, so the app can
    /// count how often people see it through the <c>Trailblazor</c> meter. Controls that share a label count together;
    /// a control without one isn't counted. It names what the control shows, never the user.</summary>
    [Parameter]
    public string? TelemetryName { get; set; }

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    [Inject]
    private ITbLocalizer Localizer { get; set; } = default!;

    private ControlTelemetry Telemetry => field ??= new(Services, GetType());

    // The value in tenths of a star, which the stars, the name and the shown value all use.
    private int _tenths;

    private double Shown => _tenths / 10d;

    private string Name => ImageLabel?.Invoke(Shown) ?? string.Format(CultureInfo.CurrentCulture,
        Localizer[TbStrings.RatingDisplayRated], Shown.ToString("0.#", CultureInfo.CurrentCulture), Max);

    // How much of a star is filled, in tenths from 0 to 10.
    private int TenthsOf(int star) => Math.Clamp(_tenths - (star - 1) * 10, 0, 10);

    private static string? FillStyle(int tenths) => tenths is > 0 and < 10
        ? FormattableString.Invariant($"--_tb-rating-display-fill: {tenths / 10d}") : null;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Max, 1);
        if (Icon?.ClassName is not null)
        {
            throw new ArgumentException("TbRatingDisplay needs an SVG icon, since its unfilled stars are outlines.",
                nameof(Icon));
        }

        // Math.Clamp keeps NaN, so it shows as 0 here.
        var value = double.IsNaN(Value) ? 0 : Math.Clamp(Value, 0, Max);
        _tenths = (int)Math.Round(value * 10, MidpointRounding.AwayFromZero);
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender) => Telemetry.Rendered(TelemetryName);
}
