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
}
