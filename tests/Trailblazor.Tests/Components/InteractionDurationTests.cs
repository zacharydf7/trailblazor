using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

// The browser times clicks on labeled controls and sends the times in batches, which TbRoot records.
public sealed class InteractionDurationTests : BunitContext
{
    private const string Module = "./_content/Trailblazor/interaction-timing.js";
    private BunitJSModuleInterop? _module;

    private sealed class NoClicks : ITelemetryFilter
    {
        public bool ShouldRecord(string telemetryName, string? action) => action != "click";
    }

    [Fact]
    public async Task Root_ShouldRecordEachTimeInTheBatch_WhenTheBrowserSendsOne()
    {
        Start();
        using var times = Collect();
        RenderPage();

        await SendAsync(new("save-draft", false, 120), new("save-draft", true, 300));

        Assert.Equal([(0.12, "pointer"), (0.3, "keyboard")], times.GetMeasurementSnapshot()
            .Select(time => (time.Value, (string?)time.Tags["trailblazor.input"])));
        var tags = times.GetMeasurementSnapshot()[0].Tags;
        Assert.Equal(("save-draft", "TbButton", "click", "server"), (tags["trailblazor.telemetry_name"],
            tags["trailblazor.component"], tags["trailblazor.action"], tags["trailblazor.render_mode"]));
        // The script drops a click the page took longer than this to answer.
        Assert.Equal(10_000.0, _module!.Invocations["watch"].Single().Arguments[1]);
    }

    [Fact]
    public async Task Root_ShouldRecordTheMenuItemsTime_WhenItWasChosen()
    {
        Start();
        using var times = Collect();
        RenderPage();
        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .AddChildContent("Archive")));
        menu.Find("[role=menuitem]").Click();

        await SendAsync(new InteractionTime("archive-trail", false, 80));

        Assert.Equal("TbMenuItem", Assert.Single(times.GetMeasurementSnapshot()).Tags["trailblazor.component"]);
    }

    [Theory]
    [InlineData("unseen-name", 120)]
    [InlineData("save-draft", -5)]
    [InlineData("save-draft", 10_001)]
    public async Task Root_ShouldRecordNothing_WhenGivenANameNoControlHereHasOrATimeOutOfRange(string name,
        double milliseconds)
    {
        Start();
        using var times = Collect();
        RenderPage();

        await SendAsync(new InteractionTime(name, false, milliseconds));

        Assert.Empty(times.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task Root_ShouldRecordNothing_WhenAFilterRefusesClicks()
    {
        Services.AddScoped<ITelemetryFilter, NoClicks>();
        Start();
        using var times = Collect();
        RenderPage();

        await SendAsync(new InteractionTime("save-draft", false, 120));

        Assert.Empty(times.GetMeasurementSnapshot());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Root_ShouldStartNoScriptAndMarkNoControl_WhenTimingOrTelemetryIsOff(bool timeInteractions,
        bool enabled)
    {
        Start(timeInteractions, enabled);

        var page = RenderPage();

        Assert.DoesNotContain(JSInterop.Invocations, invocation => invocation.Arguments.Contains(Module));
        Assert.Null(page.Find("button").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public void Button_ShouldCarryTheMarkOnlyWithATelemetryName_WhenTimingIsOn()
    {
        Start();

        var page = RenderPage();
        var unnamed = Render<TbButton>(parameters => parameters.AddChildContent("Publish"));

        Assert.Equal("save-draft", page.Find("button").GetAttribute("data-tb-telemetry"));
        Assert.Null(unnamed.Find("button").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public void Mark_ShouldBeLeftOff_WhenTheButtonOrMenuItemIsDisabled()
    {
        Start();

        var button = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "save-draft")
            .Add(button => button.Disabled, true).AddChildContent("Save"));
        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .Add(menuItem => menuItem.Disabled, true).AddChildContent("Archive")));

        Assert.Null(button.Find("button").GetAttribute("data-tb-telemetry"));
        Assert.Null(menu.Find("[role=menuitem]").GetAttribute("data-tb-telemetry"));
    }

    [Fact]
    public void Mark_ShouldBeLeftOff_WhenTheControlsRenderStatically()
    {
        Start();
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var button = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "save-draft")
            .AddChildContent("Save"));
        var menu = Render<TbMenu>(parameters => parameters.Add(menu => menu.Label, "Actions")
            .AddChildContent<TbMenuItem>(item => item.Add(menuItem => menuItem.TelemetryName, "archive-trail")
                .AddChildContent("Archive")));

        Assert.Null(button.Find("button").GetAttribute("data-tb-telemetry"));
        Assert.Null(menu.Find("[role=menuitem]").GetAttribute("data-tb-telemetry"));
    }

    private void Start(bool timeInteractions = true, bool enabled = true)
    {
        this.AddTrailblazor(options =>
        {
            options.Telemetry.TimeInteractions = timeInteractions;
            options.Telemetry.Enabled = enabled;
        });
        _module = JSInterop.SetupModule(Module);
        _module.SetupModule("watch", _ => true);
    }

    // TbRoot, which starts the script, and a labeled button, shown as it renders.
    private IRenderedComponent<TbButton> RenderPage()
    {
        Render<TbRoot>();
        return Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "save-draft")
            .AddChildContent("Save"));
    }

    private Task SendAsync(params InteractionTime[] times)
    {
        var listener = (DotNetObjectReference<BrowserListener<InteractionTime[]>>)
            _module!.Invocations["watch"].Single().Arguments[0]!;
        return listener.Value.OnChange(times);
    }

    // Scoped to this test's meter factory, so tests running alongside it don't add to its times.
    private MetricCollector<double> Collect() =>
        new(Services.GetRequiredService<IMeterFactory>(), "Trailblazor", "trailblazor.interaction.duration");
}
