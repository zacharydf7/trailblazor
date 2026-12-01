using System.Globalization;
using System.Text.RegularExpressions;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Shared;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs;

public class ThemeStudioTests : DocsTest
{
    private const string Shared = "guides/theme-studio?pr=b91c1c&se=0f766e&sed=5eead4&ne=5b6472&ra=square&fo=serif"
        + "&de=compact";

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    [Fact]
    public void ThemeStudio_ShouldRestoreEachChoice_WhenOpenedFromASharedLink()
    {
        Navigation.NavigateTo(Shared);

        var cut = PageAt("guides/theme-studio");

        Assert.Equal("#b91c1c", cut.Tb().ColorPicker("Primary").Value);
        Assert.Equal("#5eead4", cut.Tb().ColorPicker("Dark secondary").Value);
        Assert.Equal("#5b6472", cut.Tb().ColorPicker("Neutral").Value);
        Assert.Null(cut.Tb().ColorPicker("Danger").Value);
        Assert.Equal("Square", cut.Tb().Select("Corners").Text);
        Assert.Equal("Serif", cut.Tb().Select("Font").Text);
        Assert.Equal("Compact", cut.Tb().RadioGroup("Density").Checked);
        var preview = cut.Find("[role=group][aria-label='Theme preview']");
        Assert.Equal("compact", preview.GetAttribute("data-tb-density"));
        Assert.Contains("--tb-radius-md: 0", preview.GetAttribute("style"));
        Assert.Contains("--tb-font-family: Charter", preview.GetAttribute("style"));
    }

    [Fact]
    public async Task ThemeStudio_ShouldWriteTheChoicesToTheLinkInPlace_WhenTheyChange()
    {
        Navigation.NavigateTo(Shared);
        var cut = PageAt("guides/theme-studio");

        await cut.Tb().ColorPicker("Primary").ChooseAsync("#1d4ed8");
        await cut.Tb().ColorPicker("Dark secondary").Element.QuerySelector("[data-part=clear]")!.ClickAsync(new());
        await cut.Tb().Select("Corners").ChooseAsync("Large");
        await cut.Tb().RadioGroup("Density").ChooseAsync("Comfortable");
        Time.Advance(TimeSpan.FromSeconds(1));

        cut.WaitForAssertion(() => Assert.EndsWith(
            "guides/theme-studio?pr=1d4ed8&se=0f766e&ne=5b6472&ra=large&fo=serif", Navigation.Uri));
        Assert.True(Navigation.History.First().Options.ReplaceHistoryEntry);
        var exported = Code(cut, "Program.cs");
        var reopened = PageAt("guides/theme-studio");
        Assert.Equal(exported, Code(reopened, "Program.cs"));
        Assert.Equal(Code(cut, "app.css"), Code(reopened, "app.css"));
    }

    [Fact]
    public void ThemeStudio_ShouldExportTheSeedsAsCSharpAndCss_WhenOpenedFromASharedLink()
    {
        Navigation.NavigateTo(Shared);

        var cut = PageAt("guides/theme-studio");

        Assert.Equal("""
            builder.Services.AddTrailblazor(options =>
            {
                options.Theme.Palette = new Palette("brand")
                {
                    Seeds = new()
                    {
                        Primary = "#b91c1c",
                        Secondary = "#0f766e",
                        SecondaryDark = "#5eead4",
                        Neutral = "#5b6472",
                    },
                };
                options.Theme.Density = Density.Compact;
            });
            """.ReplaceLineEndings("\n"), Code(cut, "Program.cs"));
        Assert.Equal(new Palette("brand") { Seeds = StudioTheme.FromQuery(Shared.Split('?')[1]).ToSeeds() }.ToCss(),
            Code(cut, "app.css"));
        Assert.Equal("""
            :root {
                --tb-radius-sm: 0px;
                --tb-radius-md: 0px;
                --tb-radius-lg: 0px;
                --tb-radius-xl: 0px;
                --tb-font-family: Charter, "Bitstream Charter", "Sitka Text", Cambria, serif;
            }
            """.ReplaceLineEndings("\n"), Code(cut, "app.css: corners and font").TrimEnd());
    }

    [Fact]
    public async Task ThemeStudio_ShouldRestyleThePreviewAndItsExport_WhenASeedChanges()
    {
        var cut = PageAt("guides/theme-studio");
        var style = cut.Find("style").TextContent;
        var css = Code(cut, "app.css");

        await cut.Tb().ColorPicker("Primary").ChooseAsync("#b91c1c");

        Assert.Contains("[data-tb-palette=\"brand\"]", cut.Find("style").TextContent);
        Assert.NotEqual(style, cut.Find("style").TextContent);
        Assert.NotEqual(css, Code(cut, "app.css"));
        Assert.Contains("Primary = \"#b91c1c\",", Code(cut, "Program.cs"));
        Assert.Equal("brand", cut.Find("[aria-label='Theme preview']").GetAttribute("data-tb-palette"));
    }

    [Fact]
    public void ThemeStudio_ShouldListEachFailingPairWithItsRatio_WhenASeedIsTooLight()
    {
        Navigation.NavigateTo("guides/theme-studio?pr=ffff00");

        var cut = PageAt("guides/theme-studio");

        var rows = cut.FindAll("[aria-label='Contrast problems, Light mode'] tbody tr")
            .Select(row => string.Join(" ", row.Children.Select(cell => cell.TextContent.Trim()))).ToList();
        var problem = new Palette("any") { Seeds = new() { Primary = "#ffff00" } }.CheckContrast()
            .First(problem => problem.Mode == ThemeMode.Light && problem.Foreground == "--tb-color-primary");
        var ratio = problem.Ratio.ToString(CultureInfo.InvariantCulture);
        Assert.Contains($"--tb-color-primary --tb-color-background {ratio}:1 3:1", rows);
    }

    [Fact]
    public void ThemeStudio_ShouldCountTheFailingPairsOfEachModeInAStatus_WhenASeedIsTooLight()
    {
        Navigation.NavigateTo("guides/theme-studio?pr=ffff00");

        var cut = PageAt("guides/theme-studio");

        var problem = Assert.Single(new Palette("any") { Seeds = new() { Primary = "#ffff00" } }.CheckContrast());
        Assert.Equal(ThemeMode.Light, problem.Mode);
        Assert.Equal("1 pair under the minimum in light mode, none in dark mode.",
            cut.Find("p[role=status]").TextContent.Trim());
    }

    [Fact]
    public void ThemeStudio_ShouldReportNoProblemsAndNoCornerOrFontRule_WhenEverythingIsTheDefault()
    {
        var cut = PageAt("guides/theme-studio");

        Assert.Equal("No pairs under the minimum in light mode, none in dark mode.",
            cut.Find("p[role=status]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[aria-label^='Contrast problems']"));
        Assert.Empty(cut.FindAll("[aria-label='app.css: corners and font']"));
        Assert.Equal(2, Regex.Count(cut.Markup, "Every pair meets its minimum."));
    }

    private static string Code<T>(IRenderedComponent<T> cut, string label) where T : IComponent =>
        cut.Find($"[role=region][aria-label='{label}']").TextContent;
}
