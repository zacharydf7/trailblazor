namespace Trailblazor;

/// <summary>The words a <see cref="TbThemePicker"/> shows and says to screen readers. The picker's own
/// <c>AriaLabel</c> names its group of modes.</summary>
public sealed record ThemePickerLabels
{
    /// <summary>Names the light mode's button. Leave it null for the app's text for
    /// <see cref="TbStrings.ThemeLight"/>.</summary>
    public string? Light { get; init; }

    /// <summary>Names the dark mode's button. Leave it null for the app's text for <see cref="TbStrings.ThemeDark"/>.
    /// </summary>
    public string? Dark { get; init; }

    /// <summary>Names the button that follows the device's mode. Leave it null for the app's text for
    /// <see cref="TbStrings.ThemeSystem"/>.</summary>
    public string? System { get; init; }

    /// <summary>Names the group of palettes that <c>Palettes</c> adds. Leave it null for the app's text for
    /// <see cref="TbStrings.ThemePalette"/>.</summary>
    public string? Palette { get; init; }

    /// <summary>Names the group of densities that <c>ShowDensity</c> adds. Leave it null for the app's text for
    /// <see cref="TbStrings.ThemeDensity"/>.</summary>
    public string? Density { get; init; }

    /// <summary>Names the comfortable density's button. Leave it null for the app's text for
    /// <see cref="TbStrings.ThemeComfortable"/>.</summary>
    public string? Comfortable { get; init; }

    /// <summary>Names the compact density's button. Leave it null for the app's text for
    /// <see cref="TbStrings.ThemeCompact"/>.</summary>
    public string? Compact { get; init; }
}
