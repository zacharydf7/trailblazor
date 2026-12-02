using System.Reflection;
using Bunit;
using Trailblazor.Icons.Tabler;

namespace Trailblazor.Tests;

public class TablerIconsTests : BunitContext
{
    private const string Stroke = "<g fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" "
        + "stroke-linecap=\"round\" stroke-linejoin=\"round\">";

    [Fact]
    public void Render_ShouldDrawTheIconAsOutlinesOnItsGrid_WhenGivenToTbIcon()
    {
        var cut = Render<TbIcon>(parameters => parameters.Add(icon => icon.Icon, TablerIcons.Outline.Home));

        Assert.Equal("0 0 24 24", cut.Find("svg").GetAttribute("viewBox"));
        var group = cut.Find("svg > g");
        Assert.Equal("none", group.GetAttribute("fill"));
        Assert.Equal("currentColor", group.GetAttribute("stroke"));
        Assert.Equal("2", group.GetAttribute("stroke-width"));
        Assert.Equal(["M5 12l-2 0l9 -9l9 9l-2 0", "M5 12v7a2 2 0 0 0 2 2h10a2 2 0 0 0 2 -2v-7",
            "M9 21v-6a2 2 0 0 1 2 -2h2a2 2 0 0 1 2 2v6"], group.Children.Select(path => path.GetAttribute("d")));
    }

    [Fact]
    public void Styles_ShouldHaveEveryIconOnTheGridWithoutItsBoundingSquare_WhenCalled()
    {
        Assert.Equal(["Filled", "Outline"], typeof(TablerIcons).GetNestedTypes().Select(style => style.Name).Order());
        var outline = Icons(typeof(TablerIcons.Outline));
        var filled = Icons(typeof(TablerIcons.Filled));
        Assert.True(outline.Count > 5500, $"Only {outline.Count} outline icons.");
        Assert.True(filled.Count > 1300, $"Only {filled.Count} filled icons.");
        Assert.Contains("ArrowLeft", outline.Keys);
        Assert.Contains("AB2", outline.Keys);
        Assert.Subset(outline.Keys.ToHashSet(), filled.Keys.ToHashSet());

        Assert.All(outline.Values.Concat(filled.Values), icon =>
        {
            Assert.Equal("0 0 24 24", icon.ViewBox);
            Assert.DoesNotContain("M0 0h24v24H0z", icon.Svg, StringComparison.Ordinal);
        });
        Assert.All(outline.Values, icon => Assert.StartsWith(Stroke, icon.Svg, StringComparison.Ordinal));
        Assert.All(filled.Values, icon => Assert.StartsWith("<g fill=\"currentColor\">", icon.Svg,
            StringComparison.Ordinal));
    }

    private static Dictionary<string, Icon> Icons(Type style) =>
        style.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .ToDictionary(icon => icon.Name, icon => (Icon)icon.GetValue(null)!);
}
