namespace Trailblazor;

/// <summary>A pair of a seeded palette's colors under the WCAG contrast minimum, as
/// <see cref="Palette.CheckContrast"/> finds it.</summary>
/// <param name="Palette">The palette's name.</param>
/// <param name="Mode">The mode the pair is hard to read in: <see cref="ThemeMode.Light"/> or
/// <see cref="ThemeMode.Dark"/>.</param>
/// <param name="Foreground">The token drawn on top, such as <c>--tb-color-on-primary</c>.</param>
/// <param name="Background">The token beneath it, such as <c>--tb-color-primary</c>.</param>
/// <param name="Ratio">The pair's contrast, rounded down to two decimals: 3.94 for 3.94:1.</param>
/// <param name="Minimum">The contrast the pair needs: 4.5 for text, and 3 for a border, the primary, the focus ring or
/// a chart color.</param>
public sealed record ContrastProblem(string Palette, ThemeMode Mode, string Foreground, string Background,
    double Ratio, double Minimum);
