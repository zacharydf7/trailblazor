using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

// The chart color tokens as the stylesheet declares them, checked against each built-in palette's surfaces.
public class ChartColorTests
{
    private static readonly string Css =
        File.ReadAllText(Path.Combine(Repository.Root, "src", "Trailblazor", "wwwroot", "trailblazor.css"));

    private static readonly Dictionary<string, string> Palettes = Regex.Matches(Css,
            @"\[data-tb-palette=""([a-z]+)""\] \{(.*?)\}", RegexOptions.Singleline)
        .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

    private static readonly string[] Surfaces = ["--tb-color-background", "--tb-color-surface"];

    // The steps the stylesheet promises 3:1 against the surface.
    private static readonly string[] Strong =
    [
        .. Enumerable.Range(1, 8).Select(step => $"--tb-chart-series-{step}"),
        .. Enumerable.Range(5, 5).Select(step => $"--tb-chart-sequential-{step}"),
        .. new[] { 1, 2, 8, 9 }.Select(step => $"--tb-chart-diverging-{step}"),
    ];

    [Fact]
    public void ChartTokens_ShouldReachThreeToOneOnEachPalettesSurfaces_WhenInEitherMode()
    {
        var failures = new List<string>();
        foreach (var (palette, block) in Palettes)
        {
            foreach (var dark in new[] { false, true })
            {
                foreach (var surface in Surfaces)
                {
                    var under = Token(surface, dark, block);
                    failures.AddRange(Strong.Select(token => (token, ratio: Token(token, dark).ContrastWith(under)))
                        .Where(pair => pair.ratio < 3)
                        .Select(pair => $"{pair.token} on {palette}'s {surface}, {(dark ? "dark" : "light")}: "
                            + $"{pair.ratio:F2}"));
                }
            }
        }

        Assert.Empty(failures);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SequentialRamp_ShouldMoveAwayFromTheSurfaceStepByStep_WhenInEitherMode(bool dark)
    {
        var surface = Token("--tb-color-surface", dark, Palettes["graphite"]);

        var ratios = Enumerable.Range(1, 9).Select(step => Token($"--tb-chart-sequential-{step}", dark)
            .ContrastWith(surface)).ToList();

        Assert.Equal(ratios.Order(), ratios);
        Assert.Equal(9, ratios.Distinct().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DivergingRamp_ShouldGrowAwayFromAGrayMidpointOnBothSides_WhenInEitherMode(bool dark)
    {
        var surface = Token("--tb-color-surface", dark, Palettes["graphite"]);
        double Ratio(int step) => Token($"--tb-chart-diverging-{step}", dark).ContrastWith(surface);

        Assert.True(Token("--tb-chart-diverging-5", dark).C < 0.02);
        Assert.All(new[] { (4, 3), (3, 2), (2, 1), (6, 7), (7, 8), (8, 9) },
            pair => Assert.True(Ratio(pair.Item2) > Ratio(pair.Item1), $"{pair.Item2} after {pair.Item1}"));
        Assert.All(new[] { 4, 6 }, step => Assert.True(Ratio(step) > Ratio(5), $"{step} after the midpoint"));
        // The two arms are two hues, so a value's side never depends on telling two shades apart.
        Assert.True(Math.Abs(Token("--tb-chart-diverging-1", dark).H - Token("--tb-chart-diverging-9", dark).H) > 90);
    }

    // A token's color in one mode, from the palette's block when it declares the token and from :root otherwise.
    internal static OklchColor Token(string name, bool dark, string? block = null)
    {
        var declared = Regex.Match(block ?? "", $@"{name}: ([^;]+);") is { Success: true } inPalette
            ? inPalette.Groups[1].Value : Regex.Match(Css, $@"{name}: ([^;]+);").Groups[1].Value;
        var value = Regex.Match(declared, @"^light-dark\((.+?), (.+)\)$") is { Success: true } pair
            ? pair.Groups[dark ? 2 : 1].Value : declared;
        var reference = Regex.Match(value, @"^var\((--tb-[a-z]+-\d+)\)$");
        var text = value == "white" ? "oklch(1 0 0)"
            : reference.Success ? Regex.Match(Css, $@"{reference.Groups[1].Value}: (oklch\([^)]*\));").Groups[1].Value
            : value;
        Assert.True(OklchColor.TryParse(text, out var color), $"{name} is {declared}");
        return color;
    }
}
