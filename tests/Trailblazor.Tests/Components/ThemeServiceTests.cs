using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class ThemeServiceTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public ThemeServiceTests()
    {
        _module = JSInterop.SetupModule("./_content/Trailblazor/theme.js");
        _module.SetupVoid("apply", _ => true).SetVoidResult();
        _module.SetupVoid("applyPalette", _ => true).SetVoidResult();
    }

    private IThemeService Theme => Services.GetRequiredService<IThemeService>();

    [Fact]
    public async Task SetMode_ShouldApplyAndRememberTheModeAndRaiseChanged_WhenCalled()
    {
        this.AddTrailblazor();
        var changes = 0;
        Theme.Changed += () => changes++;

        await Theme.SetModeAsync(ThemeMode.Dark);

        Assert.Equal(["tbTheme", "dark", true], _module.VerifyInvoke("apply").Arguments);
        Assert.Equal((ThemeMode.Dark, 1), (Theme.Mode, changes));
    }

    [Fact]
    public async Task SetPalette_ShouldApplyWithoutRemembering_WhenRememberIsOff()
    {
        this.AddTrailblazor(options => options.Theme.Remember = false);

        await Theme.SetPaletteAsync(Palette.Moss);

        Assert.Equal(["moss", null, false], _module.VerifyInvoke("applyPalette").Arguments);
        Assert.Equal(Palette.Moss, Theme.Palette);
    }

    [Fact]
    public async Task SetPalette_ShouldApplyACustomPaletteByItsExactName_WhenGivenOne()
    {
        this.AddTrailblazor();

        await Theme.SetPaletteAsync(new Palette("Forest"));

        Assert.Equal(["Forest", null, true], _module.VerifyInvoke("applyPalette").Arguments);
        Assert.Equal("Forest", Theme.Palette.Name);
    }

    [Fact]
    public async Task SetPalette_ShouldAddThePalettesCssAndRaiseChanged_WhenThePaletteHasSeeds()
    {
        var acme = new Palette("acme") { Seeds = new() { Primary = "#0F766E" } };
        this.AddTrailblazor();
        var changes = 0;
        Theme.Changed += () => changes++;

        await Theme.SetPaletteAsync(acme);

        var style = Render<TbPaletteStyle>(parameters => parameters.Add(style => style.Palette, acme)).Find("style");
        Assert.Equal(["acme", style.TextContent, true], _module.VerifyInvoke("applyPalette").Arguments);
        Assert.Equal((acme, 1), (Theme.Palette, changes));
    }

    [Fact]
    public async Task SetDensity_ShouldApplyAndRememberTheDensityAndRaiseChanged_WhenCalled()
    {
        this.AddTrailblazor();
        var changes = 0;
        Theme.Changed += () => changes++;

        await Theme.SetDensityAsync(Density.Compact);

        Assert.Equal(["tbDensity", "compact", true], _module.VerifyInvoke("apply").Arguments);
        Assert.Equal((Density.Compact, 1), (Theme.Density, changes));
    }

    [Theory]
    [InlineData("dark", "teal", "comfortable", ThemeMode.Dark, "teal", Density.Comfortable)]
    [InlineData(null, "forest", "roomy", ThemeMode.Light, "forest", Density.Compact)]
    [InlineData("light", null, null, ThemeMode.Light, "rose", Density.Compact)]
    public async Task Load_ShouldReadWhatThePageShowsOrFallBackOnTheDefaults_WhenCalled(string? mode, string? palette,
        string? density, ThemeMode expectedMode, string expectedPalette, Density expectedDensity)
    {
        this.AddTrailblazor(options =>
        {
            options.Theme.Mode = ThemeMode.Light;
            options.Theme.Palette = Palette.Rose;
            options.Theme.Density = Density.Compact;
        });
        _module.Setup<string?[]?>("read").SetResult([mode, palette, density]);

        await Theme.LoadAsync();

        Assert.Equal((expectedMode, new Palette(expectedPalette), expectedDensity),
            (Theme.Mode, Theme.Palette, Theme.Density));
    }

    [Theory]
    [InlineData("system", "dark", true)]
    [InlineData("system", "light", false)]
    [InlineData("dark", "light", true)]
    [InlineData("light", "dark", false)]
    public async Task IsDark_ShouldFollowTheModeAndInSystemModeTheDevice_WhenLoaded(string mode, string device,
        bool dark)
    {
        this.AddTrailblazor();
        _module.Setup<string?[]?>("read").SetResult([mode, null, null, device]);

        await Theme.LoadAsync();

        Assert.Equal(dark, Theme.IsDark);
    }

    [Fact]
    public async Task SwitchDevice_ShouldChangeIsDarkAndRaiseChanged_WhenTheModeIsSystem()
    {
        this.AddTrailblazor();
        var fake = Services.GetRequiredService<FakeThemeService>();
        await fake.SetModeAsync(ThemeMode.Light);
        var changes = 0;
        fake.Changed += () => changes++;

        fake.SwitchDevice(dark: true);
        var whileLight = (fake.IsDark, changes);
        await fake.SetModeAsync(ThemeMode.System);
        changes = 0;
        fake.SwitchDevice(dark: false);
        fake.SwitchDevice(dark: true);
        fake.SwitchDevice(dark: true);

        Assert.Equal((false, 0), whileLight);
        Assert.Equal((true, 2), (fake.IsDark, changes));
    }

    [Fact]
    public async Task Load_ShouldKeepTheDevicesSetting_WhenThePageDoesNotReportIt()
    {
        this.AddTrailblazor();
        var fake = Services.GetRequiredService<FakeThemeService>();
        _module.Setup<string?[]?>("read").SetResult(["system", null, null]);
        fake.SwitchDevice(dark: true);

        await fake.LoadAsync();

        Assert.True(fake.IsDark);
    }

    [Fact]
    public async Task Load_ShouldKeepTheAppsSeededPalette_WhenThePageShowsItByName()
    {
        var brand = new Palette("brand") { Seeds = new() { Primary = "#1F5FAD" } };
        this.AddTrailblazor(options => options.Theme.Palette = brand);
        _module.Setup<string?[]?>("read").SetResult(["light", "brand", "comfortable"]);

        await Theme.LoadAsync();

        Assert.Equal(brand, Theme.Palette);
    }

    [Fact]
    public async Task Load_ShouldKeepAListedPalettesSeeds_WhenThePageShowsItByName()
    {
        var acme = new Palette("acme") { Seeds = new() { Primary = "#0F766E" } };
        this.AddTrailblazor(options => options.Theme.Palettes.Add(acme));
        _module.Setup<string?[]?>("read").SetResult(["light", "acme", "comfortable"]);

        await Theme.LoadAsync();

        Assert.Same(acme, Theme.Palette);
    }
}
