using System.Diagnostics.Metrics;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

// The docs examples' markup lists this name too, so the catalog finds it in two assemblies and must report it once.
[assembly: Trailblazor.TelemetryCatalogEntry("edit-name", "AppButton")]

namespace Trailblazor.Tests.Components;

public class TelemetryTests : BunitContext
{
    // A component nested in a generic type is generic too, though its own name has no arity.
    private static class Toolbar<T>
    {
        public sealed class ExportButton : TbButton;
    }

    private sealed class CustomerTags : ITelemetryTags
    {
        public IEnumerable<KeyValuePair<string, object?>> Tags => [new("customer", "acme")];
    }

    // A user who turned analytics off.
    private sealed class OptedOut : ITelemetryFilter
    {
        public bool ShouldRecord(string telemetryName, string? action) => false;
    }

    private sealed class Everything : ITelemetryFilter
    {
        public bool ShouldRecord(string telemetryName, string? action) => true;
    }

    private sealed class NoSorts : ITelemetryFilter
    {
        public bool ShouldRecord(string telemetryName, string? action) => action != "sort";
    }

    [Fact]
    public void TelemetryName_ShouldCountTheButtonShownOnceAndEachClick_WhenSet()
    {
        Start();
        using var shown = Collect("trailblazor.control.shown");
        using var used = Collect("trailblazor.control.used");
        var cut = RenderButton("export-csv");

        cut.Find("button").Click();
        cut.Find("button").Click();

        var measurement = Assert.Single(shown.GetMeasurementSnapshot());
        Assert.Equal("export-csv", measurement.Tags["trailblazor.telemetry_name"]);
        Assert.Equal("TbButton", measurement.Tags["trailblazor.component"]);
        Assert.Equal(2, used.GetMeasurementSnapshot().Count);
    }

    [Fact]
    public void Catalog_ShouldReportEachControlTheAppHasOnce_WhenCollected()
    {
        Start();

        var catalog = ReadCatalog();

        var entry = Assert.Single(catalog,
            measurement => Equals(measurement.Tags["trailblazor.telemetry_name"], "edit-name"));
        Assert.Equal("AppButton", entry.Tags["trailblazor.component"]);
        Assert.Equal(1, entry.Value);
    }

    [Fact]
    public void Catalog_ShouldReportTheNamesInALibrarysMarkup_WhenTheLibraryIsBuilt()
    {
        Start();

        var catalog = ReadCatalog();

        Assert.Contains(catalog, measurement => Equals(measurement.Tags["trailblazor.telemetry_name"], "trail-name")
            && Equals(measurement.Tags["trailblazor.component"], "AppTextField"));
    }

    [Fact]
    public void AppAssemblies_ShouldReachTheLibrariesAnAssemblyReferences_WhenGivenOnlyThatAssembly()
    {
        var found = TelemetryInstruments.AppAssemblies([typeof(TrailblazorBunitExtensions).Assembly]);

        // Trailblazor.Testing references bUnit, which references AngleSharp.Diffing, so the walk goes two levels deep.
        Assert.Contains(typeof(TbButton).Assembly, found);
        Assert.Contains(found, assembly => assembly.GetName().Name == "AngleSharp.Diffing");
        Assert.DoesNotContain(typeof(object).Assembly, found);
    }

    [Fact]
    public void Catalog_ShouldReportNothing_WhenTelemetryIsOff()
    {
        Start(options => options.Telemetry.Enabled = false);

        Assert.Empty(ReadCatalog());
    }

    [Fact]
    public void TelemetryName_ShouldCountTheButtonShownAgain_WhenItTakesAnotherName()
    {
        Start();
        using var shown = Collect("trailblazor.control.shown");
        var cut = RenderButton("export-csv");

        cut.Render(parameters => parameters.Add(button => button.TelemetryName, "export-pdf"));
        cut.Render(parameters => parameters.Add(button => button.Disabled, true));

        Assert.Equal(["export-csv", "export-pdf"],
            shown.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.telemetry_name"]));
    }

    [Fact]
    public void TelemetryName_ShouldNameTheComponentByItsType_WhenItIsNestedInAGenericType()
    {
        Start();
        using var used = Collect("trailblazor.control.used");
        var cut = Render<Toolbar<int>.ExportButton>(parameters => parameters
            .Add(button => button.TelemetryName, "export-csv"));

        cut.Find("button").Click();

        Assert.Equal("ExportButton", Assert.Single(used.GetMeasurementSnapshot()).Tags["trailblazor.component"]);
    }

    [Fact]
    public void TelemetryName_ShouldCountNothing_WhenTheButtonHasNone()
    {
        Start();
        using var shown = Collect("trailblazor.control.shown");
        using var used = Collect("trailblazor.control.used");
        var cut = RenderButton(null);

        cut.Find("button").Click();

        Assert.Empty(shown.GetMeasurementSnapshot());
        Assert.Empty(used.GetMeasurementSnapshot());
    }

    [Fact]
    public void TelemetryName_ShouldNotCountAUse_WhenTheButtonIsDisabled()
    {
        Start();
        using var used = Collect("trailblazor.control.used");
        var cut = RenderButton("export-csv", disabled: true);

        cut.Find("button").Click();

        Assert.Empty(used.GetMeasurementSnapshot());
    }

    [Fact]
    public void Telemetry_ShouldCountNothing_WhenTheAppTurnsItOff()
    {
        Start(options => options.Telemetry.Enabled = false);
        using var shown = Collect("trailblazor.control.shown");
        using var used = Collect("trailblazor.control.used");
        var cut = RenderButton("export-csv");

        cut.Find("button").Click();

        Assert.Empty(shown.GetMeasurementSnapshot());
        Assert.Empty(used.GetMeasurementSnapshot());
    }

    [Fact]
    public void Telemetry_ShouldAddTheAppsOwnTags_WhenTheAppRegistersThem()
    {
        Services.AddScoped<ITelemetryTags, CustomerTags>();
        Start();
        using var used = Collect("trailblazor.control.used");
        var cut = RenderButton("export-csv");

        cut.Find("button").Click();

        Assert.Equal("acme", Assert.Single(used.GetMeasurementSnapshot()).Tags["customer"]);
    }

    [Fact]
    public void TelemetryFilter_ShouldStopEveryCount_WhenAnyFilterSaysNo()
    {
        Services.AddScoped<ITelemetryFilter, Everything>();
        Services.AddScoped<ITelemetryFilter, OptedOut>();
        Start();
        using var shown = Collect("trailblazor.control.shown");
        using var used = Collect("trailblazor.control.used");
        var cut = RenderButton("export-csv");

        cut.Find("button").Click();

        Assert.Empty(shown.GetMeasurementSnapshot());
        Assert.Empty(used.GetMeasurementSnapshot());
    }

    [Fact]
    public void TelemetryFilter_ShouldDropOnlyWhatItRefuses_WhenItReadsTheAction()
    {
        Services.AddScoped<ITelemetryFilter, NoSorts>();
        Start();
        using var used = Collect("trailblazor.control.used");
        var telemetry = Services.GetRequiredService<Telemetry>();

        telemetry.ControlUsed("trail-grid", typeof(TbDataGrid<string>), "sort");
        telemetry.ControlUsed("trail-grid", typeof(TbDataGrid<string>), "page");

        Assert.Equal(["page"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public void TelemetryFilter_ShouldStopTheFailureCountButKeepTheLog_WhenItSaysNo()
    {
        var logs = new FakeLogCollector();
        Services.AddLogging(logging => logging.AddProvider(new FakeLoggerProvider(logs)));
        Services.AddScoped<ITelemetryFilter, OptedOut>();
        Start();
        using var failed = Collect("trailblazor.control.failed");
        var telemetry = new ControlTelemetry(Services, typeof(TbDataGrid<string>));

        telemetry.Failed("trail-grid", "Trails", "load", new IOException("Down"));

        // Opting out of analytics never hides a failure the app has to fix.
        Assert.Equal(["TbDataGrid trail-grid failed to load."], logs.GetSnapshot().Select(log => log.Message));
        Assert.Empty(failed.GetMeasurementSnapshot());
    }

    [Fact]
    public void Meter_ShouldCarryThePackagesVersion_WhenCreated()
    {
        var version = typeof(TbButton).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;

        var meters = PublishInstruments().Select(instrument => instrument.Meter.Version).Distinct();

        // The version without the commit after the plus, as OpenTelemetry's own instrumentation gives it.
        Assert.Equal([version.Split('+')[0]], meters);
        Assert.Equal(version.Split('+')[0], Telemetry.Spans.Version);
        Assert.NotEmpty(version.Split('+')[0]);
    }

    [Fact]
    public void TelemetryName_ShouldLeaveTheButtonWorking_WhenTrailblazorIsNotRegistered()
    {
        // Every app's renderer reports whether it's interactive; only a bare bUnit context has to be told.
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var clicks = 0;
        var cut = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "export-csv")
            .Add(button => button.OnClick, () => clicks++)
            .Add(button => button.ChildContent, (RenderFragment)(builder => builder.AddContent(0, "Export"))));

        cut.Find("button").Click();

        Assert.Equal(1, clicks);
    }

    [Fact]
    public void TelemetryCatalog_ShouldListEveryInstrumentOfTheMeter_WhenTheMeterIsCreated()
    {
        var published = PublishInstruments();

        Assert.Equal([Telemetry.NameTag, Telemetry.ComponentTag], TelemetryCatalog.CommonTags);
        Assert.Equal(Telemetry.ActionTag, TelemetryCatalog.ActionTag);
        Assert.Equal(Telemetry.InputTag, TelemetryCatalog.InputTag);
        Assert.Equal(Telemetry.OutcomeTag, TelemetryCatalog.OutcomeTag);
        Assert.Equal(Telemetry.ErrorTypeTag, TelemetryCatalog.ErrorTypeTag);
        Assert.Equal(Telemetry.RenderModeTag, TelemetryCatalog.RenderModeTag);
        Assert.Equal(TelemetryCatalog.Instruments.Select(instrument => (TelemetryCatalog.MeterName, instrument.Name,
                instrument.Kind, (string?)instrument.Unit, (string?)instrument.Description)),
            published.Select(instrument => (instrument.Meter.Name, instrument.Name,
                instrument.GetType().Name.Split('`')[0], instrument.Unit, instrument.Description)));
    }

    [Fact]
    public void Histograms_ShouldAdviseSecondsSizedBuckets_WhenTheMeterIsCreated()
    {
        var advised = PublishInstruments().OfType<Histogram<double>>()
            .ToDictionary(histogram => histogram.Name, histogram => histogram.Advice?.HistogramBucketBoundaries);

        Assert.Equal(TelemetryCatalog.Instruments.Where(instrument => instrument.Kind == "Histogram")
            .ToDictionary(instrument => instrument.Name, instrument => instrument.Buckets), advised);
        var loads = advised["trailblazor.load.duration"]!;
        // No OpenTelemetry SDK here to bucket a recording: a value's bucket is the count of boundaries below it.
        Assert.NotEqual(loads.Count(bucket => bucket < 0.08), loads.Count(bucket => bucket < 4.9));
    }

    // The instruments this test's own meter factory publishes, so tests running alongside it don't add theirs.
    private static List<Instrument> PublishInstruments()
    {
        using var provider = new ServiceCollection().AddTrailblazor().BuildServiceProvider();
        var factory = provider.GetRequiredService<IMeterFactory>();
        var published = new List<Instrument>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, _) =>
        {
            if (instrument.Meter.Scope == factory)
            {
                published.Add(instrument);
            }
        };
        listener.Start();

        provider.GetRequiredService<TelemetryInstruments>();
        return published;
    }

    private void Start(Action<TrailblazorOptions>? configure = null)
    {
        this.AddTrailblazor(configure);
    }

    private IReadOnlyList<CollectedMeasurement<int>> ReadCatalog()
    {
        using var catalog = new MetricCollector<int>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.catalog");
        Services.GetRequiredService<TelemetryInstruments>();
        catalog.RecordObservableInstruments();
        return catalog.GetMeasurementSnapshot();
    }

    // Scoped to this test's meter factory, so tests running alongside it don't add to its counts.
    private MetricCollector<long> Collect(string instrument) =>
        new(Services.GetRequiredService<IMeterFactory>(), "Trailblazor", instrument);

    private IRenderedComponent<TbButton> RenderButton(string? telemetryName, bool disabled = false) =>
        Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, telemetryName)
            .Add(button => button.Disabled, disabled)
            .Add(button => button.ChildContent, (RenderFragment)(builder => builder.AddContent(0, "Export"))));
}
