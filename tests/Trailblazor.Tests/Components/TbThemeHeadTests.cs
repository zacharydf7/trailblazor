using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Trailblazor.Tests.Components;

public class TbThemeHeadTests : BunitContext
{
    private static readonly Func<int, object?> Itself = value => value;

    [Fact]
    public void Render_ShouldGiveItsScriptTheAppsDefaults_WhenCalled()
    {
        this.AddTrailblazor(options =>
        {
            options.Theme.Mode = ThemeMode.Dark;
            options.Theme.Palette = Palette.Plum;
            options.Theme.Density = Density.Compact;
            options.Theme.Remember = false;
        });

        var script = Render<TbThemeHead>().Find("script");

        Assert.Equal("_content/Trailblazor/theme-head.js", script.GetAttribute("src"));
        Assert.Equal(["dark", "plum", "compact", "false"], [script.GetAttribute("data-mode"),
            script.GetAttribute("data-palette"), script.GetAttribute("data-density"),
            script.GetAttribute("data-remember")]);
    }

    [Fact]
    public void Render_ShouldGiveItsScriptACustomPaletteByItsExactName_WhenOneIsSet()
    {
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("Forest"));

        var script = Render<TbThemeHead>().Find("script");

        Assert.Equal("Forest", script.GetAttribute("data-palette"));
    }

    [Fact]
    public void Render_ShouldWriteNoStyle_WhenThePaletteHasNoSeeds()
    {
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("forest"));

        Assert.Empty(Render<TbThemeHead>().FindAll("style"));
    }

    [Fact]
    public void Render_ShouldWriteThePalettesTokens_WhenThePaletteHasSeeds()
    {
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("brand")
        {
            Seeds = new() { Primary = "#1F5FAD", Neutral = "#5B6472" },
        });

        var css = Render<TbThemeHead>().Find("style").TextContent;

        Assert.Contains("[data-tb-palette=\"brand\"] {", css);
        Assert.Contains("--tb-color-primary: light-dark(oklch(", css);
        Assert.Contains("--tb-color-neutral-subtle: light-dark(oklch(", css);
    }

    [Fact]
    public void Render_ShouldWriteEachSeededPaletteOnce_WhenTheAppListsOthers()
    {
        var brand = new Palette("brand") { Seeds = new() { Primary = "#1F5FAD" } };
        this.AddTrailblazor(options =>
        {
            options.Theme.Palette = brand;
            options.Theme.Palettes.Add(brand);
            options.Theme.Palettes.Add(new Palette("acme") { Seeds = new() { Primary = "#0F766E" } });
            options.Theme.Palettes.Add(Palette.Moss);
        });

        var css = Render<TbThemeHead>().Find("style").TextContent;

        Assert.Equal(1, Count(css, "[data-tb-palette=\"brand\"] {"));
        Assert.Equal(1, Count(css, "[data-tb-palette=\"acme\"] {"));
        Assert.DoesNotContain("moss", css);
    }

    [Fact]
    public void Render_ShouldWarnAboutAListedPalette_WhenItsColorsAreHardToRead()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<SeededPalettes>>(new FakeLogger<SeededPalettes>(logs));
        this.AddTrailblazor(options => options.Theme.Palettes.Add(new Palette("lemon")
        {
            Seeds = new() { Primary = "#FFD84D" },
        }));

        Render<TbThemeHead>();

        Assert.Contains(logs.GetSnapshot(), log => log.Message.StartsWith("Palette lemon in light mode: "));
    }

    [Fact]
    public void Render_ShouldWarnAboutThePairsCheckContrastGives_WhenTheColorsAreHardToRead()
    {
        var lemon = new Palette("lemon") { Seeds = new() { Primary = "#FFD84D", Chart = ["#F5F5A0"] } };
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<SeededPalettes>>(new FakeLogger<SeededPalettes>(logs));
        this.AddTrailblazor(options => options.Theme.Palette = lemon);

        Render<TbThemeHead>();

        var problems = lemon.CheckContrast();
        Assert.NotEmpty(problems);
        Assert.Equal(logs.GetSnapshot().Select(log => log.Message), problems.Select(problem => string.Create(
            CultureInfo.InvariantCulture, $"Palette {problem.Palette} in {problem.Mode.ToString().ToLowerInvariant()} "
                + $"mode: {problem.Foreground} on {problem.Background} has a contrast of {problem.Ratio}:1, under the "
                + $"{problem.Minimum}:1 minimum.")));
    }

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    [Fact]
    public void Render_ShouldColorTheChartsSlotsWithTheSeeds_WhenThePaletteHasChartSeeds()
    {
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("brand")
        {
            Seeds = new() { Primary = "#1F5FAD", Chart = ["#1F5FAD", "oklch(0.6 0.15 60)"] },
        });

        var css = Render<TbThemeHead>().Find("style").TextContent;
        var chart = Render<TbChart<int>>(parameters => parameters.Add(chart => chart.Items, [1, 2])
            .Add(chart => chart.X, value => value).Add(chart => chart.Title, "Visits")
            .Add(chart => chart.ChildContent, builder =>
            {
                foreach (var name in new[] { "Lake", "Ridge", "Valley" })
                {
                    builder.OpenComponent<TbBarSeries<int>>(0);
                    builder.SetKey(name);
                    builder.AddComponentParameter(1, nameof(TbBarSeries<int>.Name), name);
                    builder.AddComponentParameter(2, nameof(TbBarSeries<int>.Value), Itself);
                    builder.CloseComponent();
                }
            }));

        // The first two slots take the seeds, and the third keeps the stylesheet's color.
        Assert.Contains("--tb-chart-series-1: light-dark(oklch(", css);
        Assert.Contains("--tb-chart-series-2: light-dark(oklch(0.6 0.15 60), oklch(", css);
        Assert.DoesNotContain("--tb-chart-series-3", css);
        Assert.Equal(["tb-chart__series--1", "tb-chart__series--2", "tb-chart__series--3"],
            chart.FindAll("g[data-series]").Select(series => series.ClassName));
    }

    [Fact]
    public void Render_ShouldPutTheNonceOnItsScriptAndStyle_WhenGivenOne()
    {
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("brand")
        {
            Seeds = new() { Primary = "#1F5FAD" },
        });

        var cut = Render<TbThemeHead>(parameters => parameters.Add(head => head.Nonce, "r4nd0m"));

        Assert.Equal(("r4nd0m", "r4nd0m"),
            (cut.Find("script").GetAttribute("nonce"), cut.Find("style").GetAttribute("nonce")));
    }

    [Fact]
    public void Render_ShouldLeaveOutTheNonce_WhenNoneIsGiven()
    {
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("brand")
        {
            Seeds = new() { Primary = "#1F5FAD" },
        });

        var cut = Render<TbThemeHead>();

        Assert.False(cut.Find("script").HasAttribute("nonce") || cut.Find("style").HasAttribute("nonce"));
    }

    [Fact]
    public void Render_ShouldWarnOnceAboutEachHardToReadPair_WhenRenderedAgain()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<SeededPalettes>>(new FakeLogger<SeededPalettes>(logs));
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("lemon")
        {
            Seeds = new() { Primary = "#FFD84D" },
        });

        Render<TbThemeHead>();
        Render<TbThemeHead>();

        var warnings = logs.GetSnapshot().Where(log => log.Level == LogLevel.Warning).Select(log => log.Message)
            .ToList();
        Assert.Contains(warnings, warning =>
            warning.StartsWith("Palette lemon in light mode: --tb-color-primary on --tb-color-background has a contrast"));
        Assert.Equal(warnings.Count, warnings.Distinct().Count());
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenTheSeedsReadWellInBothModes()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<SeededPalettes>>(new FakeLogger<SeededPalettes>(logs));
        this.AddTrailblazor(options => options.Theme.Palette = new Palette("brand")
        {
            Seeds = new() { Primary = "#1F5FAD", Neutral = "#5B6472" },
        });

        Render<TbThemeHead>();

        Assert.Empty(logs.GetSnapshot());
    }

    [Fact]
    public void Render_ShouldNotWarn_WhenContrastWarningsAreOff()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<SeededPalettes>>(new FakeLogger<SeededPalettes>(logs));
        this.AddTrailblazor(options =>
        {
            options.Theme.Palette = new Palette("lemon") { Seeds = new() { Primary = "#FFD84D" } };
            options.WarnAboutContrast = false;
        });

        var cut = Render<TbThemeHead>();

        Assert.Contains("[data-tb-palette=\"lemon\"]", cut.Find("style").TextContent);
        Assert.Empty(logs.GetSnapshot());
    }
}
