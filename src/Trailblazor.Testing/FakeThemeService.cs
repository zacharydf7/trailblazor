namespace Trailblazor.Testing;

/// <summary>Stands in for the theme service in bUnit, and lets a test switch the device between light and dark.
/// <c>AddTrailblazor()</c> registers it as the <see cref="IThemeService"/>; get it from <c>Services</c> to call
/// <see cref="SwitchDevice"/> and check what a canvas or chart draws in dark mode. <see cref="LoadAsync"/>, which a
/// <c>TbThemePicker</c> calls on its first render, keeps the mode, palette and density the test has set, as a browser
/// does.</summary>
public sealed class FakeThemeService : IThemeService
{
    private readonly ThemeService _theme;

    internal FakeThemeService(ThemeService theme) => _theme = theme;

    /// <inheritdoc />
    public ThemeMode Mode => _theme.Mode;

    /// <inheritdoc />
    public Palette Palette => _theme.Palette;

    /// <inheritdoc />
    public Density Density => _theme.Density;

    /// <inheritdoc />
    public bool IsDark => _theme.IsDark;

    /// <inheritdoc />
    public event Action? Changed
    {
        add => _theme.Changed += value;
        remove => _theme.Changed -= value;
    }

    /// <inheritdoc />
    public Task LoadAsync() => _theme.LoadAsync();

    /// <inheritdoc />
    public Task SetModeAsync(ThemeMode mode) => _theme.SetModeAsync(mode);

    /// <inheritdoc />
    public Task SetPaletteAsync(Palette palette) => _theme.SetPaletteAsync(palette);

    /// <inheritdoc />
    public Task SetDensityAsync(Density density) => _theme.SetDensityAsync(density);

    /// <summary>Switches the device to dark or light, as its settings or the time of day would. In System mode that
    /// changes <see cref="IsDark"/> and raises <see cref="Changed"/>. A later <see cref="LoadAsync"/> keeps it, since
    /// bUnit's page doesn't report the device.</summary>
    public void SwitchDevice(bool dark) => _theme.SetDeviceDark(dark);
}
