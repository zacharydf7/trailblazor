namespace Trailblazor;

/// <summary>App-wide carousel settings, set in <c>AddTrailblazor(options => ...)</c>.</summary>
public sealed class CarouselSettings
{
    /// <summary>Whether a carousel with an <c>AutoPlayInterval</c> starts turning its slides by itself. When false,
    /// each one starts stopped, as it does for someone who asks for reduced motion, and its start button turns the
    /// slides. Defaults to true.</summary>
    public bool AutoPlay { get; set; } = true;
}
