namespace Trailblazor;

/// <summary>Reads and changes the page's theme mode (light, dark or the device's setting), its palette and its
/// density. <c>AddTrailblazor()</c> registers it.</summary>
public interface IThemeService
{
    /// <summary>The mode the page shows, as of the last <see cref="LoadAsync"/> or change.</summary>
    ThemeMode Mode { get; }

    /// <summary>The palette the page shows, as of the last <see cref="LoadAsync"/> or change.</summary>
    Palette Palette { get; }

    /// <summary>The density the page shows, as of the last <see cref="LoadAsync"/> or change.</summary>
    Density Density { get; }

    /// <summary>Whether the page shows dark, for drawing that has to match it, such as a canvas or a map: true in dark
    /// mode, false in light, and in System mode whether the device is set to dark. The device's setting is known once
    /// <see cref="LoadAsync"/> has run.</summary>
    bool IsDark { get; }

    /// <summary>Raised after the mode, palette or density changes, or is loaded, and when the device switches between
    /// light and dark while the mode is System and <see cref="TbRoot"/> runs interactively (see
    /// <see cref="TbRoot.HostRenderMode"/>).</summary>
    event Action? Changed;

    /// <summary>Reads the mode, palette and density the page shows, which <see cref="TbThemeHead"/> may have restored
    /// from an earlier visit. Call it once the page is interactive.</summary>
    Task LoadAsync();

    /// <summary>Shows the page in a mode, and remembers it when <see cref="ThemeSettings.Remember"/> is on.</summary>
    Task SetModeAsync(ThemeMode mode);

    /// <summary>Shows the page in a palette, built in or your own, and remembers it when
    /// <see cref="ThemeSettings.Remember"/> is on. A palette with <see cref="Palette.Seeds"/> adds its CSS to the
    /// page, and a remembered one's CSS comes back with it before the next visit's page paints. After a reload,
    /// <see cref="IThemeService.Palette"/> keeps the seeds only of a palette in <see cref="ThemeSettings.Palette"/> or
    /// <see cref="ThemeSettings.Palettes"/>.</summary>
    Task SetPaletteAsync(Palette palette);

    /// <summary>Shows the page in a density, and remembers it when <see cref="ThemeSettings.Remember"/> is on.
    /// </summary>
    Task SetDensityAsync(Density density);
}
