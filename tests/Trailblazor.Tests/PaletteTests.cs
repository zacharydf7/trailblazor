namespace Trailblazor.Tests;

public class PaletteTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Palette_ShouldRejectTheName_WhenGivenNoName(string name) =>
        Assert.Throws<ArgumentException>(() => new Palette(name));

    [Fact]
    public void Palette_ShouldEqualTheBuiltInOfTheSameName_WhenNamedLikeOne() =>
        Assert.Equal(Palette.Cobalt, new Palette("cobalt"));

    [Fact]
    public void CheckContrast_ShouldFindNothing_WhenTheSeedsReadWellInBothModes() =>
        Assert.Empty(new Palette("acme") { Seeds = new() { Primary = "#0F766E", Neutral = "#5B6472" } }.CheckContrast());

    [Fact]
    public void CheckContrast_ShouldThrow_WhenThePaletteHasNoSeeds() =>
        Assert.Throws<InvalidOperationException>(() => Palette.Moss.CheckContrast());

    [Fact]
    public void ToCss_ShouldWriteThePalettesRuleInTheThemesLayer_WhenItHasSeeds()
    {
        var css = new Palette("acme") { Seeds = new() { Primary = "oklch(0.5 0.2 30)" } }.ToCss();

        Assert.StartsWith("@layer tb.reset, tb.tokens, tb.themes, tb.components, tb.utilities;\n"
            + "@layer tb.themes {\n    [data-tb-palette=\"acme\"] {\n", css);
        Assert.Contains("\n        --tb-color-primary: light-dark(oklch(0.5 0.2 30), ", css);
        Assert.EndsWith("    }\n}\n", css);
    }

    [Fact]
    public void ToCss_ShouldThrowNamingThePalette_WhenItHasNoSeeds()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Palette.Moss.ToCss());

        Assert.Equal("Palette moss has no seeds to write CSS from.", error.Message);
    }
}
