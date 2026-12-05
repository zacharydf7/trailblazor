using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TbThemePickerTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public TbThemePickerTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/theme.js");
        _module.SetupVoid("apply", _ => true).SetVoidResult();
        _module.SetupVoid("applyPalette", _ => true).SetVoidResult();
        _module.Setup<string?[]?>("read").SetResult(["light", "graphite", "comfortable"]);
        JSInterop.SetupModule("./_content/Trailblazor/toggle-group.js").SetupModule("attachToggleGroup", _ => true);
    }

    [Fact]
    public void Render_ShouldPressNothing_WhenItHasNotReadThePageYet()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<TbThemePicker>();

        Assert.All(cut.FindAll("button"), item => Assert.Equal("false", item.GetAttribute("aria-pressed")));
        Assert.False(cut.Find("[role=group]").HasAttribute("aria-busy"));
    }

    [Fact]
    public void Render_ShouldBeBusy_WhenItIsStillReadingThePage()
    {
        var read = _module.Setup<string?[]?>("read");
        var cut = Render<TbThemePicker>();

        var busy = cut.Find("[role=group]").GetAttribute("aria-busy");
        read.SetResult(["dark", "graphite", "comfortable"]);

        cut.WaitForAssertion(() => Assert.False(cut.Find("[role=group]").HasAttribute("aria-busy")));
        Assert.Equal("true", busy);
    }

    [Fact]
    public async Task ToggleGroupHelper_ShouldChooseAndReadTheMode_WhenThePickerIsInteractive()
    {
        var cut = Render<TbThemePicker>();
        cut.WaitForAssertion(() => Assert.Equal("true", Item(cut, "Light").GetAttribute("aria-pressed")));

        await cut.Tb().ToggleGroup("Theme").ChooseAsync("Dark");

        Assert.Equal(["Dark"], cut.Tb().ToggleGroup("Theme").Pressed);
        Assert.Equal(["tbTheme", "dark", true], _module.VerifyInvoke("apply").Arguments);
    }

    [Fact]
    public void TelemetryName_ShouldCountTheModeChosen_WhenGiven()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<TbThemePicker>(parameters => parameters.Add(picker => picker.TelemetryName, "header-theme"));

        cut.WaitForAssertion(() => Assert.Equal("true", Item(cut, "Light").GetAttribute("aria-pressed")));
        Item(cut, "Dark").Click();

        Assert.Equal(["choose_dark"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public void Click_ShouldPressTheLoadedModeThenSetTheOnePressed_WhenInteractive()
    {
        var cut = Render<TbThemePicker>();

        cut.WaitForAssertion(() => Assert.Equal("true", Item(cut, "Light").GetAttribute("aria-pressed")));
        Item(cut, "Dark").Click();

        Assert.Equal(["tbTheme", "dark", true], _module.VerifyInvoke("apply").Arguments);
        Assert.Equal("true", Item(cut, "Dark").GetAttribute("aria-pressed"));
        Assert.Equal("Theme", cut.Find("[role=group]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Labels_ShouldNameTheButtons_WhenGiven()
    {
        var cut = Render<TbThemePicker>(parameters => parameters.Add(picker => picker.Labels,
            new ThemePickerLabels { Light = "Hell", Dark = "Dunkel", System = "Wie das Gerät" }));

        Assert.Equal(["Hell", "Dunkel", "Wie das Gerät"],
            cut.FindAll("button").Select(item => item.GetAttribute("aria-label")));
    }

    [Fact]
    public void Render_ShouldOfferOnlyTheModesInOneGroup_WhenNoPalettesOrDensityAreAsked()
    {
        var cut = Render<TbThemePicker>(parameters => parameters.Add(picker => picker.Class, "header-theme"));

        Assert.Equal(["Theme"], cut.FindAll("[role=group]").Select(group => group.GetAttribute("aria-label")));
        Assert.Contains("header-theme", cut.Find("[role=group]").ClassList);
        Assert.Empty(cut.FindAll(".tb-theme-picker"));
    }

    [Fact]
    public void Palettes_ShouldOfferEachPaletteWithItsSwatchAfterTheModes_WhenGiven()
    {
        var cut = Render<TbThemePicker>(parameters => parameters
            .Add(picker => picker.Palettes, [Palette.Graphite, Palette.Cobalt])
            .Add(picker => picker.Class, "header-theme"));

        Assert.Equal(["Color mode", "Palette"],
            cut.FindAll("[role=group]").Select(group => group.GetAttribute("aria-label")));
        Assert.Equal(["Graphite", "Cobalt"], cut.Tb().ToggleGroup("Palette").Element.QuerySelectorAll("button")
            .Select(item => item.TextContent.Trim()));
        Assert.Equal(["graphite", "cobalt"], cut.FindAll("[data-part=swatch]")
            .Select(swatch => swatch.GetAttribute("data-tb-palette")));
        Assert.All(cut.FindAll("[data-part=swatch]"),
            swatch => Assert.Equal("true", swatch.GetAttribute("aria-hidden")));
        Assert.Equal(["tb-theme-picker", "header-theme"], cut.Find(".tb-theme-picker").ClassList);
        Assert.DoesNotContain("header-theme", cut.Find("[role=group]").ClassList);
    }

    [Fact]
    public async Task Palettes_ShouldPressTheShownPaletteThenSetTheOneChosen_WhenInteractive()
    {
        _module.Setup<string?[]?>("read").SetResult(["light", "cobalt", "comfortable"]);
        var cut = Render<TbThemePicker>(parameters => parameters
            .Add(picker => picker.Palettes, [Palette.Graphite, Palette.Cobalt, Palette.Teal]));
        var palettes = cut.Tb().ToggleGroup("Palette");
        cut.WaitForAssertion(() => Assert.Equal(["Cobalt"], palettes.Pressed));

        await palettes.ChooseAsync("Teal");

        Assert.Equal(["Teal"], palettes.Pressed);
        Assert.Equal(Palette.Teal, Services.GetRequiredService<IThemeService>().Palette);
        Assert.Equal(["teal", null, true], _module.VerifyInvoke("applyPalette").Arguments);
    }

    [Fact]
    public async Task Palettes_ShouldOfferASelectWithSwatches_WhenThereAreMoreThanFour()
    {
        var four = Render<TbThemePicker>(parameters =>
            parameters.Add(picker => picker.Palettes, [.. Palette.BuiltIn.Take(4)]));
        var cut = Render<TbThemePicker>(parameters =>
            parameters.Add(picker => picker.Palettes, [.. Palette.BuiltIn.Take(5)]));
        var palettes = cut.Tb().Select("Palette");
        cut.WaitForAssertion(() => Assert.Equal("Graphite", palettes.Text));

        await palettes.ChooseAsync("Sand");

        Assert.Equal(["Color mode", "Palette"],
            four.FindAll("[role=group]").Select(group => group.GetAttribute("aria-label")));
        Assert.Equal(["Color mode"], cut.FindAll("[role=group]").Select(group => group.GetAttribute("aria-label")));
        Assert.Equal(["Graphite", "Cobalt", "Slate", "Sand", "Indigo"], palettes.Options);
        Assert.Equal(["graphite", "cobalt", "slate", "sand", "indigo"], cut.FindAll("[role=option] [data-part=swatch]")
            .Select(swatch => swatch.GetAttribute("data-tb-palette")));
        Assert.Equal(Palette.Sand, Services.GetRequiredService<IThemeService>().Palette);
        Assert.Equal("Sand", palettes.Text);
    }

    [Fact]
    public void Palettes_ShouldSelectNoPalette_WhenThePagesPaletteIsNotAmongMoreThanFour()
    {
        var cut = Render<TbThemePicker>(parameters =>
            parameters.Add(picker => picker.Palettes, [.. Palette.BuiltIn.Skip(1).Take(5)]));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.Tb().ToggleGroup("Color mode").Pressed));

        Assert.Equal("graphite", Services.GetRequiredService<IThemeService>().Palette.Name);
        Assert.Null(cut.Tb().Select("Palette").Text);
    }

    [Fact]
    public async Task ShowDensity_ShouldPressTheShownDensityThenSetTheOneChosen_WhenInteractive()
    {
        var cut = Render<TbThemePicker>(parameters => parameters.Add(picker => picker.ShowDensity, true));
        var densities = cut.Tb().ToggleGroup("Density");
        cut.WaitForAssertion(() => Assert.Equal(["Comfortable"], densities.Pressed));

        await densities.ChooseAsync("Compact");

        Assert.Equal(["Compact"], densities.Pressed);
        Assert.Equal(["Color mode", "Density"],
            cut.FindAll("[role=group]").Select(group => group.GetAttribute("aria-label")));
        Assert.Equal(["tbDensity", "compact", true], _module.VerifyInvoke("apply").Arguments);
    }

    [Fact]
    public void Render_ShouldPressNoPaletteOrDensityAndBeBusy_WhenItIsStillReadingThePage()
    {
        _module.Setup<string?[]?>("read");

        var cut = Render<TbThemePicker>(parameters => parameters
            .Add(picker => picker.Palettes, [Palette.Graphite]).Add(picker => picker.ShowDensity, true));

        Assert.All(cut.FindAll("[role=group]"), group => Assert.Equal("true", group.GetAttribute("aria-busy")));
        Assert.All(cut.FindAll("button"), item => Assert.Equal("false", item.GetAttribute("aria-pressed")));
    }

    [Fact]
    public async Task TelemetryName_ShouldCountThePaletteAndDensityChosen_WhenGiven()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<TbThemePicker>(parameters => parameters.Add(picker => picker.TelemetryName, "header-theme")
            .Add(picker => picker.Palettes, [Palette.Graphite, Palette.Cobalt])
            .Add(picker => picker.ShowDensity, true));
        cut.WaitForAssertion(() => Assert.Equal(["Graphite"], cut.Tb().ToggleGroup("Palette").Pressed));

        await cut.Tb().ToggleGroup("Palette").ChooseAsync("Cobalt");
        await cut.Tb().ToggleGroup("Density").ChooseAsync("Compact");
        await cut.Tb().ToggleGroup("Density").ChooseAsync("Comfortable");

        Assert.Equal(["choose_palette", "choose_compact", "choose_comfortable"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public void Labels_ShouldNameTheGroupsDensitiesAndPalettes_WhenGiven()
    {
        var cut = Render<TbThemePicker>(parameters => parameters
            .Add(picker => picker.Labels, new ThemePickerLabels
            {
                ColorMode = "Farbmodus",
                Palette = "Farbpalette",
                Density = "Dichte",
                Comfortable = "Bequem",
                Compact = "Kompakt",
            })
            .Add(picker => picker.Palettes, [Palette.Graphite, new Palette("acme-blue")])
            .Add(picker => picker.PaletteText, palette => palette == Palette.Graphite ? "Standard" : "Acme")
            .Add(picker => picker.ShowDensity, true));

        Assert.Equal(["Farbmodus", "Farbpalette", "Dichte"],
            cut.FindAll("[role=group]").Select(group => group.GetAttribute("aria-label")));
        Assert.Equal(["Standard", "Acme"], cut.Tb().ToggleGroup("Farbpalette").Element.QuerySelectorAll("button")
            .Select(item => item.TextContent.Trim()));
        Assert.Equal(["Bequem", "Kompakt"], cut.Tb().ToggleGroup("Dichte").Element.QuerySelectorAll("button")
            .Select(item => item.TextContent.Trim()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AriaLabel_ShouldNameTheModesGroupOverItsDefault_WhenGiven(bool showDensity)
    {
        var cut = Render<TbThemePicker>(parameters => parameters.Add(picker => picker.AriaLabel, "Appearance")
            .Add(picker => picker.Labels, new ThemePickerLabels { ColorMode = "Farbmodus" })
            .Add(picker => picker.ShowDensity, showDensity));

        Assert.Equal("Appearance", cut.Find("[role=group]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Labels_ShouldKeepTheThemeName_WhenTheModesAreTheOnlyGroup()
    {
        var cut = Render<TbThemePicker>(parameters =>
            parameters.Add(picker => picker.Labels, new ThemePickerLabels { ColorMode = "Farbmodus" }));

        Assert.Equal("Theme", cut.Find("[role=group]").GetAttribute("aria-label"));
    }

    private static IElement Item(IRenderedComponent<TbThemePicker> cut, string name) =>
        cut.Find($"button[aria-label='{name}']");
}
