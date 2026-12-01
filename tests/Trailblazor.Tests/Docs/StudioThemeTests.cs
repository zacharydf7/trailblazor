using Trailblazor.Docs.Shared;

namespace Trailblazor.Tests.Docs;

public class StudioThemeTests
{
    [Fact]
    public void ToSeeds_ShouldSetEachSeedFromItsKey_WhenGivenAllThirteenKeys()
    {
        var theme = StudioTheme.FromQuery("?pr=100001&prd=100002&se=100003&sed=100004&ne=100005&su=100006"
            + "&sud=100007&wa=100008&wad=100009&da=10000a&dad=10000b&in=10000c&ind=10000d");

        Assert.Equal(new PaletteSeeds
        {
            Primary = "#100001", PrimaryDark = "#100002", Secondary = "#100003", SecondaryDark = "#100004",
            Neutral = "#100005", Success = "#100006", SuccessDark = "#100007", Warning = "#100008",
            WarningDark = "#100009", Danger = "#10000a", DangerDark = "#10000b", Info = "#10000c", InfoDark = "#10000d",
        }, theme.ToSeeds());
    }

    [Fact]
    public void FromQuery_ShouldKeepTheDefaults_WhenGivenValuesItDoesNotKnow()
    {
        var theme = StudioTheme.FromQuery("?pr=zzz&ra=bogus&de=x");

        Assert.Equal(new PaletteSeeds { Primary = StudioTheme.DefaultPrimary }, theme.ToSeeds());
        Assert.Equal((StudioTheme.DefaultCorners, StudioTheme.DefaultFont, Density.Comfortable),
            (theme.Corners, theme.FontFamily, theme.Density));
        Assert.All(theme.Query().Where(pair => pair.Key != StudioTheme.Primary.Key), pair => Assert.Null(pair.Value));
    }
}
