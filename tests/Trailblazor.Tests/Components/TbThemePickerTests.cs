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

    private static IElement Item(IRenderedComponent<TbThemePicker> cut, string name) =>
        cut.Find($"button[aria-label='{name}']");
}
