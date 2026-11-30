using System.ComponentModel;
using System.Reflection;
using Bunit;
using Trailblazor.Icons.Generator;
using Trailblazor.Icons.Material;

namespace Trailblazor.Tests;

public class MaterialSymbolsTests : BunitContext
{
    private static readonly Type[] Styles = typeof(MaterialSymbols).GetNestedTypes();

    [Fact]
    public void Render_ShouldDrawTheSymbolOnItsGrid_WhenGivenToTbIcon()
    {
        var cut = Render<TbIcon>(parameters => parameters.Add(icon => icon.Icon, MaterialSymbols.Outlined.Search));

        Assert.Equal("0 -960 960 960", cut.Find("svg").GetAttribute("viewBox"));
        Assert.StartsWith("M796-121", cut.Find("svg > path").GetAttribute("d"));
    }

    [Fact]
    public void Styles_ShouldEachHaveEverySymbolAsOnePath_WhenCalled()
    {
        Assert.Equal(["Outlined", "OutlinedFilled", "Rounded", "RoundedFilled", "Sharp", "SharpFilled"],
            Styles.Select(style => style.Name).Order());
        var names = Names(typeof(MaterialSymbols.Outlined));
        var symbols = typeof(MaterialSymbols.Outlined).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Count(icon => !Hidden(icon));
        Assert.True(symbols > 3900, $"Only {symbols} symbols.");
        Assert.Contains("_10k", names);
        Assert.Contains("AddCircle", names);
        foreach (var style in Styles)
        {
            Assert.Equal(names, Names(style));
            foreach (var icon in Icons(style))
            {
                Assert.Equal("0 -960 960 960", icon.ViewBox);
                Assert.Matches("^<path d=\"[Mm][^\"]+\" />$", icon.Svg);
            }
        }
    }

    [Fact]
    public void Filled_ShouldDifferFromPlain_WhenTheSymbolHasAFilledForm()
    {
        Assert.NotEqual(MaterialSymbols.Outlined.Home, MaterialSymbols.OutlinedFilled.Home);
        Assert.NotEqual(MaterialSymbols.Rounded.Home, MaterialSymbols.Outlined.Home);
        Assert.Equal(MaterialSymbols.Outlined.Search, MaterialSymbols.OutlinedFilled.Search);
    }

    [Fact]
    public void Aliases_ShouldReturnTheSymbolGoogleRenamedTheirNameTo_WhenGivenAnOlderMaterialIconsName()
    {
        var names = File.ReadLines(Path.Combine(Docs.Repository.Root, "src", "Trailblazor.Icons.Material",
                "MaterialIconsNames.txt"))
            .Where(line => line.Length > 0 && !line.StartsWith('#')).Select(line => line.Split(' ')).ToList();
        var renamed = names.Where(name => name[1] != "-").ToList();
        Assert.True(renamed.Count > 250, $"Only {renamed.Count} renamed names.");

        Assert.Equal(MaterialSymbols.Outlined.Favorite, MaterialSymbols.OutlinedFilled.FavoriteBorder);
        Assert.Equal(MaterialSymbols.OutlinedFilled.Check, MaterialSymbols.OutlinedFilled.Done);
        Assert.Equal(MaterialSymbols.OutlinedFilled.PauseCircle, MaterialSymbols.Outlined.PauseCircleFilled);
        foreach (var style in Styles)
        {
            // An outline name returns the plain style's symbol in a filled style, and a filled name the filled style's
            // in a plain one, as OutlinedFilled has Outlined's and Outlined has OutlinedFilled's.
            var isFilled = style.Name.EndsWith("Filled", StringComparison.Ordinal);
            var plain = isFilled ? typeof(MaterialSymbols).GetNestedType(style.Name[..^"Filled".Length])! : style;
            var filled = isFilled ? style : typeof(MaterialSymbols).GetNestedType($"{style.Name}Filled")!;
            Assert.Equal(renamed.Select(name => IconSet.PropertyName(name[0])).Order(StringComparer.Ordinal),
                style.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(Hidden).Select(alias => alias.Name)
                    .Order(StringComparer.Ordinal));
            foreach (var name in names)
            {
                var alias = style.GetProperty(IconSet.PropertyName(name[0])!);
                var symbol = name[1] == "-" ? null
                    : (name[2..].Contains("outline") ? plain : name[2..].Contains("filled") ? filled : style)
                        .GetProperty(IconSet.PropertyName(name[1])!);
                Assert.True(Equals(symbol?.GetValue(null), alias?.GetValue(null)),
                    $"{style.Name}'s {name[0]} doesn't return {name[1]}.");
            }
        }
    }

    private static bool Hidden(PropertyInfo icon) =>
        icon.GetCustomAttribute<EditorBrowsableAttribute>()?.State == EditorBrowsableState.Never;

    private static List<string> Names(Type style) =>
        style.GetProperties(BindingFlags.Public | BindingFlags.Static).Select(icon => icon.Name).Order().ToList();

    private static IEnumerable<Icon> Icons(Type style) =>
        style.GetProperties(BindingFlags.Public | BindingFlags.Static).Select(icon => (Icon)icon.GetValue(null)!);
}
