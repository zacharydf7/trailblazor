using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Without a theme.js of the test's own, as an app's tests run.
public class FakeThemeServiceTests : BunitContext
{
    private IThemeService Theme => Services.GetRequiredService<IThemeService>();

    [Fact]
    public async Task Load_ShouldKeepWhatTheTestSet_WhenCalledAfterwards()
    {
        this.AddTrailblazor();
        await Theme.SetModeAsync(ThemeMode.Dark);
        await Theme.SetPaletteAsync(Palette.Moss);
        await Theme.SetDensityAsync(Density.Compact);

        await Theme.LoadAsync();

        Assert.Equal((ThemeMode.Dark, true, Palette.Moss, Density.Compact),
            (Theme.Mode, Theme.IsDark, Theme.Palette, Theme.Density));
    }

    [Fact]
    public async Task ThemePicker_ShouldShowTheModeTheTestSet_WhenRenderedAfterwards()
    {
        this.AddTrailblazor();
        await Theme.SetModeAsync(ThemeMode.Dark);

        var cut = Render<TbThemePicker>();

        Assert.Equal(["Dark"], cut.FindAll("[aria-pressed=true]").Select(choice => choice.GetAttribute("aria-label")));
        Assert.Equal(ThemeMode.Dark, Theme.Mode);
    }
}
