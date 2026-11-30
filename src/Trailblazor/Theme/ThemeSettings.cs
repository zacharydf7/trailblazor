namespace Trailblazor;

/// <summary>The theme a page starts with, set through <see cref="TrailblazorOptions.Theme"/>.</summary>
public sealed class ThemeSettings
{
    /// <summary>Light, dark, or the device's own setting. Defaults to <see cref="ThemeMode.System"/>.</summary>
    public ThemeMode Mode { get; set; } = ThemeMode.System;

    /// <summary>The page's colors, a built-in palette or your own. Defaults to
    /// <see cref="Trailblazor.Palette.Graphite"/>.</summary>
    public Palette Palette { get; set; } = Palette.Graphite;

    /// <summary>The app's other palettes, such as one for each customer's brand. <see cref="TbThemeHead"/> writes the
    /// CSS of each one that has <see cref="Trailblazor.Palette.Seeds"/>, so a region's <c>data-tb-palette</c> or
    /// <see cref="IThemeService.SetPaletteAsync"/> can choose it by name, and a remembered one keeps its seeds.
    /// </summary>
    public IList<Palette> Palettes { get; } = [];

    /// <summary>How tall controls, items and rows are. Defaults to <see cref="Trailblazor.Density.Comfortable"/>.
    /// </summary>
    public Density Density { get; set; } = Density.Comfortable;

    /// <summary>Remembers the user's choice in the browser, so the next visit starts with it. On by default.</summary>
    public bool Remember { get; set; } = true;
}
