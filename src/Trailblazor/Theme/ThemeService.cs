using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Trailblazor.Primitives;

namespace Trailblazor;

internal sealed class ThemeService(JsModuleLoader modules, IOptions<TrailblazorOptions> options) : IThemeService
{
    internal const string Module = "./_content/Trailblazor/theme.js";
    private readonly ThemeSettings _settings = options.Value.Theme;
    private bool _deviceDark;

    public ThemeMode Mode { get; private set; } = options.Value.Theme.Mode;

    public Palette Palette { get; private set; } = options.Value.Theme.Palette;

    public Density Density { get; private set; } = options.Value.Theme.Density;

    public bool IsDark => Mode == ThemeMode.Dark || Mode == ThemeMode.System && _deviceDark;

    public event Action? Changed;

    public async Task LoadAsync()
    {
        var module = await modules.ImportOnceAsync(Module);
        // A bUnit test has no page to read and answers null, which keeps what the test has set.
        if (await module.InvokeAsync<string?[]?>("read") is { } shown)
        {
            Take(shown);
        }

        Changed?.Invoke();
    }

    private void Take(string?[] shown)
    {
        Mode = Enum.TryParse<ThemeMode>(shown[0], ignoreCase: true, out var mode) ? mode : _settings.Mode;
        // The app's own palettes keep their seeds, so each still equals the one in the options.
        Palette = string.IsNullOrWhiteSpace(shown[1]) ? _settings.Palette
            : _settings.Palettes.Prepend(_settings.Palette).FirstOrDefault(palette => palette.Name == shown[1])
                ?? new Palette(shown[1]!);
        Density = Enum.TryParse<Density>(shown[2], ignoreCase: true, out var density) ? density : _settings.Density;
        // A page that doesn't say keeps what the device last reported, as a bUnit test's SwitchDevice does.
        if (shown.Length > 3 && shown[3] is { } device)
        {
            _deviceDark = device == "dark";
        }
    }

    // The device switched between light and dark, as TbRoot's ThemeWatch hears it; the page shows it only in System
    // mode.
    internal void SetDeviceDark(bool dark)
    {
        if (_deviceDark == dark)
        {
            return;
        }

        _deviceDark = dark;
        if (Mode == ThemeMode.System)
        {
            Changed?.Invoke();
        }
    }

    public async Task SetModeAsync(ThemeMode mode)
    {
        await ApplyAsync("tbTheme", mode.ToString().ToLowerInvariant());
        Mode = mode;
        Changed?.Invoke();
    }

    public async Task SetPaletteAsync(Palette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        // The CSS goes even for a palette TbThemeHead writes, so a standalone app, which has none, remembers it too.
        var css = palette.Seeds is null ? null : SeededPalette.Build(palette).ToCss();
        var module = await modules.ImportOnceAsync(Module);
        await module.InvokeVoidAsync("applyPalette", palette.Name, css, _settings.Remember);
        Palette = palette;
        Changed?.Invoke();
    }

    public async Task SetDensityAsync(Density density)
    {
        await ApplyAsync("tbDensity", density.ToString().ToLowerInvariant());
        Density = density;
        Changed?.Invoke();
    }

    private async Task ApplyAsync(string name, string value)
    {
        var module = await modules.ImportOnceAsync(Module);
        await module.InvokeVoidAsync("apply", name, value, _settings.Remember);
    }
}
