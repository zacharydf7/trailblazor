using System.Text.RegularExpressions;
using Trailblazor.Tests.Docs;

namespace Trailblazor.Tests;

public partial class SeededPaletteTests
{
    private static readonly string Css =
        File.ReadAllText(Path.Combine(Repository.Root, "src", "Trailblazor", "wwwroot", "trailblazor.css"));

    [Fact]
    public void Tokens_ShouldMatchTheBuiltInCobalt_WhenSeededWithItsColors()
    {
        var cobalt = Seeded(new()
        {
            Primary = Scale("blue", 600), PrimaryDark = Scale("blue", 400),
            Secondary = Scale("rose", 600), SecondaryDark = Scale("rose", 400),
            Success = "oklch(0.52 0.17 155)", SuccessDark = "oklch(0.71 0.14 155)", Warning = "oklch(0.71 0.14 80)",
            Danger = "oklch(0.52 0.17 30)", DangerDark = "oklch(0.71 0.14 30)",
            Info = "oklch(0.52 0.17 220)", InfoDark = "oklch(0.71 0.14 220)",
        });
        var block = Regex.Match(Css, @"\[data-tb-palette=""cobalt""\] \{(.*?)\}", RegexOptions.Singleline)
            .Groups[1].Value;

        foreach (var token in cobalt.Tokens.Where(token => !token.Name.StartsWith("--tb-color-on-")))
        {
            // A built-in warning is one color for both modes.
            var declared = Regex.Match(block, $@"{token.Name}: (?:light-dark\((.+?), (.+?)\)|(oklch\([^)]*\)));");
            Assert.True(declared.Success, token.Name);
            var (light, dark) = declared.Groups[3].Success ? (declared.Groups[3].Value, declared.Groups[3].Value)
                : (declared.Groups[1].Value, declared.Groups[2].Value);
            Assert.Equal((Resolve(light), Resolve(dark)), (token.Light.ToCss(), token.Dark.ToCss()));
        }
    }

    [Fact]
    public void ToCss_ShouldStateTheStylesheetsLayerOrder_WhenCalled()
    {
        var css = Seeded(new() { Primary = "#1F5FAD" }).ToCss();

        Assert.StartsWith(LayerOrder().Match(Css).Value, css);
        Assert.Contains("@layer tb.themes {\n    [data-tb-palette=\"brand\"] {", css);
        Assert.Contains("--tb-color-primary: light-dark(oklch(", css);
    }

    [Fact]
    public void ContrastProblems_ShouldBeNone_WhenSeededLikeEachBuiltInAccent()
    {
        foreach (var hue in new[] { "blue", "teal", "violet", "rose" })
        {
            var palette = Seeded(new() { Primary = Scale(hue, 600), PrimaryDark = Scale(hue, 400),
                Neutral = "#5B6472" });

            Assert.Empty(palette.ContrastProblems());
        }
    }

    [Fact]
    public void ContrastProblems_ShouldNameThePairModeAndRatio_WhenThePrimaryIsTooLightOnWhite()
    {
        var palette = Seeded(new() { Primary = "#FFD84D" });

        var problem = Assert.Single(palette.ContrastProblems(), problem => problem is
            { Mode: ThemeMode.Light, Foreground: "--tb-color-primary", Background: "--tb-color-background" });
        Assert.Equal(("brand", 3), (problem.Palette, problem.Minimum));
        Assert.InRange(problem.Ratio, 1, 2);
    }

    [Fact]
    public void ContrastProblems_ShouldBeNone_WhenSeededWithEachBuiltInPalettesStatusColors()
    {
        // The default palette reads the stylesheet's shades, and the others give their own colors.
        foreach (var block in Regex.Matches(Css, @"\[data-tb-palette=""[a-z]+""\] \{(.*?)\}", RegexOptions.Singleline)
            .Select(match => match.Groups[1].Value)
            .Where(block => block.Contains("--tb-color-success: light-dark(oklch")))
        {
            string Light(string status) =>
                Regex.Match(block, $@"--tb-color-{status}: (?:light-dark\()?(oklch\([^)]*\))").Groups[1].Value;
            string Dark(string status) =>
                Regex.Match(block, $@"--tb-color-{status}: light-dark\(oklch\([^)]*\), (oklch\([^)]*\))")
                    .Groups[1].Value;
            var palette = Seeded(new()
            {
                Primary = "#1F5FAD", Success = Light("success"), SuccessDark = Dark("success"),
                Warning = Light("warning"), Danger = Light("danger"), DangerDark = Dark("danger"),
                Info = Light("info"), InfoDark = Dark("info"),
            });

            Assert.Empty(palette.ContrastProblems());
        }
    }

    [Fact]
    public void Tokens_ShouldKeepTheWarningForDarkModeAndLightenTheOthers_WhenNoDarkFormsAreSeeded()
    {
        var palette = Seeded(new()
        {
            Primary = "#1F5FAD", Warning = "oklch(0.75 0.15 70)", Danger = "oklch(0.5 0.2 30)",
        });

        var warning = palette.Tokens.Single(token => token.Name == "--tb-color-warning");
        var danger = palette.Tokens.Single(token => token.Name == "--tb-color-danger");
        Assert.Equal(warning.Light, warning.Dark);
        Assert.Equal(0.69, danger.Dark.L, 0.001);
        Assert.Equal(OklchColor.White, palette.Tokens.Single(token => token.Name == "--tb-color-on-danger").Light);
        Assert.NotEqual(OklchColor.White, palette.Tokens.Single(token => token.Name == "--tb-color-on-warning").Light);
        // A status left out keeps the stylesheet's color, so a region with this palette doesn't take another's.
        var success = palette.Tokens.Single(token => token.Name == "--tb-color-success");
        Assert.Equal((new OklchColor(0.52, 0.17, 150), new OklchColor(0.71, 0.14, 150)), (success.Light, success.Dark));
    }

    [Fact]
    public void ContrastProblems_ShouldNameTheWarningsPress_WhenTheWarningIsTooDarkForDarkText()
    {
        // White text reads on this dark warning, but its hover and press get lighter, as a warning's do.
        var palette = Seeded(new() { Primary = "#1F5FAD", Warning = "oklch(0.55 0.15 70)" });

        Assert.Contains(palette.ContrastProblems(), problem => problem is
            { Mode: ThemeMode.Light, Foreground: "--tb-color-on-warning", Background: "--tb-color-warning-active" });
    }

    [Fact]
    public void Tokens_ShouldTintTheGraysWithTheNeutral_WhenANeutralIsSeeded()
    {
        OklchColor.TryParse("#7A5B3C", out var brown);

        var palette = Seeded(new() { Primary = "#1F5FAD", Neutral = "#7A5B3C" });

        var text = palette.Tokens.Single(token => token.Name == "--tb-color-text");
        Assert.Equal(brown.H, text.Light.H, 0.001);
        Assert.Equal(0.33, text.Light.L, 0.001);
        Assert.Equal(brown.C * 0.015 / 0.018, text.Light.C, 0.0001);
    }

    [Fact]
    public void Tokens_ShouldLightenThePrimaryForDarkMode_WhenNoDarkPrimaryIsSeeded()
    {
        var palette = Seeded(new() { Primary = "oklch(0.5 0.2 30)" });

        var primary = palette.Tokens.Single(token => token.Name == "--tb-color-primary");
        Assert.Equal(new OklchColor(0.69, 0.164, 30), primary.Dark with { L = Math.Round(primary.Dark.L, 3),
            C = Math.Round(primary.Dark.C, 3) });
    }

    [Fact]
    public void Tokens_ShouldTakeTheStylesheetsSecondary_WhenNoSecondaryIsSeeded()
    {
        var palette = Seeded(new() { Primary = "oklch(0.5 0.2 30)" });
        var block = Regex.Match(Css, @":where\(:root\),\s*\[data-tb-palette=""graphite""\] \{(.*?)\}",
            RegexOptions.Singleline).Groups[1].Value;

        var declared = Regex.Match(block, @"--tb-color-secondary: light-dark\((.+?), (.+?)\);");
        var secondary = palette.Tokens.Single(token => token.Name == "--tb-color-secondary");
        Assert.Equal((Resolve(declared.Groups[1].Value), Resolve(declared.Groups[2].Value)),
            (secondary.Light.ToCss(), secondary.Dark.ToCss()));
        Assert.Contains(palette.Tokens, token => token.Name == "--tb-color-on-secondary");
    }

    [Fact]
    public void Tokens_ShouldPairTheSeededDarkSecondaryWithTheStylesheetsLightOne_WhenOnlySecondaryDarkIsSeeded()
    {
        var palette = Seeded(new() { Primary = "oklch(0.5 0.2 30)", SecondaryDark = "oklch(0.7 0.15 140)" });
        var block = Regex.Match(Css, @":where\(:root\),\s*\[data-tb-palette=""graphite""\] \{(.*?)\}",
            RegexOptions.Singleline).Groups[1].Value;

        var declared = Regex.Match(block, @"--tb-color-secondary: light-dark\((.+?), (.+?)\);");
        var secondary = palette.Tokens.Single(token => token.Name == "--tb-color-secondary");
        Assert.Equal(Resolve(declared.Groups[1].Value), secondary.Light.ToCss());
        Assert.NotEqual(Resolve(declared.Groups[2].Value), secondary.Dark.ToCss());
    }

    [Fact]
    public void Tokens_ShouldSetTheChartSeriesInOrder_WhenChartSeedsAreGiven()
    {
        var palette = Seeded(new()
        {
            Primary = "#1F5FAD", Chart = ["oklch(0.5 0.15 260)", "oklch(0.55 0.15 150)"],
            ChartDark = ["oklch(0.7 0.12 260)"],
        });

        var series = palette.Tokens.Where(token => token.Name.StartsWith("--tb-chart-")).ToList();
        Assert.Equal(["--tb-chart-series-1", "--tb-chart-series-2"], series.Select(token => token.Name));
        Assert.Equal((new OklchColor(0.5, 0.15, 260), new OklchColor(0.7, 0.12, 260)),
            (series[0].Light, series[0].Dark));
        // A dark color left out is a lighter form of the light one, as for the primary.
        Assert.Equal(new OklchColor(0.74, 0.123, 150), series[1].Dark with { L = Math.Round(series[1].Dark.L, 3),
            C = Math.Round(series[1].Dark.C, 3) });
        Assert.Contains("--tb-chart-series-2: light-dark(oklch(0.55 0.15 150), oklch(", palette.ToCss());
        Assert.Empty(palette.ContrastProblems());
    }

    [Fact]
    public void ContrastProblems_ShouldNameAChartColor_WhenItIsTooLightOnTheSurface()
    {
        var palette = Seeded(new() { Primary = "#1F5FAD", Chart = ["#1F5FAD", "#FFD84D"] });

        Assert.Contains(palette.ContrastProblems(), problem => problem is
            { Mode: ThemeMode.Light, Foreground: "--tb-chart-series-2", Background: "--tb-color-surface", Minimum: 3 });
        Assert.DoesNotContain(palette.ContrastProblems(), problem => problem.Foreground == "--tb-chart-series-1");
    }

    [Fact]
    public void ContrastProblems_ShouldBeNone_WhenSeededWithTheStylesheetsSeriesColors()
    {
        string Shade(int slot, bool dark) => ChartColorTests.Token($"--tb-chart-series-{slot}", dark).ToCss();

        var palette = Seeded(new()
        {
            Primary = "#1F5FAD", Chart = [.. Enumerable.Range(1, 8).Select(slot => Shade(slot, false))],
            ChartDark = [.. Enumerable.Range(1, 8).Select(slot => Shade(slot, true))],
        });

        Assert.Empty(palette.ContrastProblems());
    }

    [Fact]
    public void Seeds_ShouldRejectTheChartColors_WhenThereAreMoreThanEight()
    {
        var error = Assert.Throws<ArgumentException>(() => new PaletteSeeds
        {
            Primary = "#1F5FAD", ChartDark = [.. Enumerable.Repeat("#1F5FAD", 9)],
        });

        Assert.Equal("ChartDark", error.ParamName);
    }

    [Fact]
    public void Seeds_ShouldBeEqual_WhenTheirChartColorsAreTheSameInTheSameOrder()
    {
        PaletteSeeds Seeds(params string[] chart) => new() { Primary = "#1F5FAD", Chart = [.. chart] };

        Assert.Equal(Seeds("#1F5FAD", "#C2410C"), Seeds("#1F5FAD", "#C2410C"));
        Assert.Equal(Seeds("#1F5FAD", "#C2410C").GetHashCode(), Seeds("#1F5FAD", "#C2410C").GetHashCode());
        Assert.NotEqual(Seeds("#1F5FAD", "#C2410C"), Seeds("#C2410C", "#1F5FAD"));
        Assert.NotEqual(Seeds("#1F5FAD"), new PaletteSeeds { Primary = "#1F5FAD" });
        Assert.NotEqual(Seeds("#1F5FAD"), Seeds("#1F5FAD") with { Neutral = "#5B6472" });
    }

    [Fact]
    public void Build_ShouldThrow_WhenThereAreMoreDarkChartColorsThanLightOnes()
    {
        var palette = new Palette("brand") { Seeds = new() { Primary = "#1F5FAD", ChartDark = ["#5B8FD6"] } };

        var error = Assert.Throws<ArgumentException>(() => SeededPalette.Build(palette));

        Assert.Contains("ChartDark has more colors (1) than Chart (0)", error.Message);
    }

    [Fact]
    public void ToCss_ShouldKeepTheNameInsideItsString_WhenTheNameHasQuotesOrMarkup()
    {
        var css = SeededPalette.Build(new Palette("a\"b</style>") { Seeds = new() { Primary = "#1F5FAD" } }).ToCss();

        Assert.Contains("[data-tb-palette=\"a\\\"b\\3C /style>\"]", css);
        Assert.DoesNotContain("</", css);
    }

    [Theory]
    [InlineData("blue")]
    [InlineData("rgb(0 0 255)")]
    public void Seeds_ShouldRejectTheColor_WhenItIsNeitherHexNorOklch(string color)
    {
        var error = Assert.Throws<ArgumentException>(() => new PaletteSeeds { Primary = "#1F5FAD", Neutral = color });
        var chart = Assert.Throws<ArgumentException>(() => new PaletteSeeds
        {
            Primary = "#1F5FAD", Chart = ["#1F5FAD", color],
        });

        Assert.Equal(("Neutral", "Chart"), (error.ParamName, chart.ParamName));
    }

    private static SeededPalette Seeded(PaletteSeeds seeds) =>
        SeededPalette.Build(new Palette("brand") { Seeds = seeds });

    private static string Scale(string hue, int step) =>
        Regex.Match(Css, $@"--tb-{hue}-{step}: (oklch\([^)]*\));").Groups[1].Value;

    private static string Resolve(string value) => value switch
    {
        "white" => "oklch(1 0 0)",
        _ => Regex.Match(value, @"^var\((--tb-[a-z]+-\d+)\)$") is { Success: true } reference
            ? Regex.Match(Css, $@"{reference.Groups[1].Value}: (oklch\([^)]*\));").Groups[1].Value
            : value,
    };

    [GeneratedRegex(@"@layer tb\.reset[^;]*;")]
    private static partial Regex LayerOrder();
}
