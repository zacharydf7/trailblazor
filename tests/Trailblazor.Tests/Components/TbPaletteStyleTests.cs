using Bunit;

namespace Trailblazor.Tests.Components;

public class TbPaletteStyleTests : BunitContext
{
    private static readonly Palette Acme = new("acme")
    {
        Seeds = new() { Primary = "#0F766E", Neutral = "#5B6472", Chart = ["#0F766E", "#B4531F"] },
    };

    [Fact]
    public void Render_ShouldWriteWhatTheThemeHeadWrites_WhenGivenTheSamePalette()
    {
        this.AddTrailblazor(options => options.Theme.Palette = Acme);

        var head = Render<TbThemeHead>().Find("style").TextContent;
        var style = Render<TbPaletteStyle>(parameters => parameters.Add(style => style.Palette, Acme));

        Assert.Equal(head, style.Find("style").TextContent);
    }

    [Fact]
    public void Render_ShouldWriteOneStyleWithTheNonceInTheThemesLayer_WhenGivenANonce()
    {
        this.AddTrailblazor();

        var cut = Render<TbPaletteStyle>(parameters => parameters.Add(style => style.Palette, Acme)
            .Add(style => style.Nonce, "r4nd0m"));

        var style = Assert.Single(cut.FindAll("style"));
        Assert.Equal("r4nd0m", style.GetAttribute("nonce"));
        Assert.Contains("@layer tb.themes {\n    [data-tb-palette=\"acme\"] {", style.TextContent);
    }

    [Fact]
    public void Render_ShouldWriteNothing_WhenThePaletteHasNoSeeds()
    {
        this.AddTrailblazor();

        var cut = Render<TbPaletteStyle>(parameters => parameters.Add(style => style.Palette, Palette.Moss));

        Assert.Empty(cut.Markup.Trim());
    }

    [Fact]
    public void Render_ShouldWriteTheNewColors_WhenThePaletteChanges()
    {
        this.AddTrailblazor();
        var cut = Render<TbPaletteStyle>(parameters => parameters.Add(style => style.Palette, Acme));

        cut.Render(parameters => parameters.Add(style => style.Palette,
            Acme with { Seeds = new() { Primary = "oklch(0.5 0.2 30)" } }));

        Assert.Contains("--tb-color-primary: light-dark(oklch(0.5 0.2 30), ", cut.Find("style").TextContent);
    }
}
