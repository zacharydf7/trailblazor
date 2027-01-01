using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

// The Trailblazor source is heard across the whole test run, so each test here that reads spans uses a telemetry name
// no other test uses, and finds its spans by it.
public sealed class TbPdfViewerTelemetryTests : BunitContext
{
    private readonly ConcurrentQueue<Activity> _ended = new();
    private readonly ActivityListener _listener;

    public TbPdfViewerTelemetryTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
        _listener = new()
        {
            ShouldListenTo = source => source.Name == "Trailblazor",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _ended.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    private FakePdfViewer Viewer { get; }

    private MetricCollector<T> Collect<T>(string instrument) where T : struct =>
        new(Services.GetRequiredService<IMeterFactory>(), "Trailblazor", instrument);

    private IRenderedComponent<TbPdfViewer> RenderViewer(string telemetryName, PdfViewerController controller,
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null) =>
        Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(viewer => viewer.Source, "/a.pdf").Add(viewer => viewer.TelemetryName, telemetryName)
                .Add(viewer => viewer.Controller, controller);
            more?.Invoke(parameters);
        });

    /// <summary>Clicks a toolbar button, found by its accessible name.</summary>
    private static Task ClickAsync(IRenderedComponent<TbPdfViewer> viewer, string name) => viewer.FindAll("button")
        .Single(button => (button.GetAttribute("aria-label") ?? button.TextContent) == name)
        .ClickAsync(new MouseEventArgs());

    private static IEnumerable<string?> Actions(MetricCollector<long> used) =>
        used.GetMeasurementSnapshot().Select(use => (string?)use.Tags["trailblazor.action"]);

    [Fact]
    public async Task Telemetry_ShouldCountEachSearchFromTheBarAndNotOnesForANewDocument_WhenNamed()
    {
        using var used = Collect<long>("trailblazor.control.used");
        Viewer.PageText = ["Ridge"];
        var viewer = RenderViewer("guide-viewer", new(), parameters => parameters.Add(component => component.SearchOpen, true));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await viewer.Tb().TextField("Find in document").EnterAsync("ridge");
        await ClickAsync(viewer, "Results");
        await viewer.Find("[data-part=search] button[aria-label=Results]").ClickAsync(new MouseEventArgs());
        await ClickAsync(viewer, "Match case");
        await ClickAsync(viewer, "Next match");
        await viewer.Tb().TextField("Find in document").EnterAsync("Ridge");
        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        Assert.Equal(["open", "search", "search_results", "search", "search", "open"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountShownOnceAndEachUse_WhenNamed()
    {
        using var shown = Collect<long>("trailblazor.control.shown");
        using var used = Collect<long>("trailblazor.control.used");
        var controller = new PdfViewerController();
        var viewer = RenderViewer("statement-viewer", controller);
        await Viewer.LoadDocumentAsync(pageCount: 3);
        await controller.SetToolAsync(PdfTool.DrawRectangle);

        var id = await Viewer.SimulateDrawAsync(new PageRect(100, 100, 50, 40));
        await Viewer.SimulateEditAsync(id, new PageRect(110, 100, 50, 40), EditGesture.Move);
        await controller.SetToolAsync(PdfTool.Select);
        await Viewer.SimulateEditAsync(id, new PageRect(110, 100, 80, 40), EditGesture.Resize);
        await Viewer.SimulateDeleteKeyAsync(id);
        await ClickAsync(viewer, "Next page");
        await ClickAsync(viewer, "Zoom in");
        await viewer.Tb().Select("Zoom").ChooseAsync("Fit page");
        await ClickAsync(viewer, "Rotate clockwise");
        viewer.Render();

        var shownOnce = Assert.Single(shown.GetMeasurementSnapshot());
        Assert.Equal(("statement-viewer", "TbPdfViewer"), ((string?)shownOnce.Tags["trailblazor.telemetry_name"],
            (string?)shownOnce.Tags["trailblazor.component"]));
        Assert.Equal(["open", "draw", "move", "resize", "delete", "page", "zoom", "zoom", "rotate"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldSayWhatMadeTheUse_WhenAButtonIsClickedOrItsShortcutPressed()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var viewer = RenderViewer("rotate-viewer", new PdfViewerController(), parameters => parameters
            .Add(component => component.Shortcuts, PdfViewerShortcuts.Default with { Rotate = "Mod+Shift+L" }));
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await viewer.Find("button[aria-label='Rotate clockwise']").ClickAsync(new() { Detail = 1 });
        await viewer.Tb().Hotkey("Mod+Shift+L").PressAsync();

        Assert.Equal(["open:", "rotate:pointer", "rotate:keyboard"], used.GetMeasurementSnapshot().Select(use =>
            $"{use.Tags["trailblazor.action"]}:{use.Tags.GetValueOrDefault("trailblazor.input")}"));
    }

    [Fact]
    public async Task Telemetry_ShouldCountADownload_WhenTheToolbarDownloads()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var viewer = RenderViewer("download-viewer", new PdfViewerController());
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await ClickAsync(viewer, "Download");

        Assert.Equal(["open", "download"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountAPrint_WhenTheToolbarPrints()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var viewer = RenderViewer("print-viewer", new PdfViewerController());
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await ClickAsync(viewer, "Print");

        Assert.Equal(["open", "print"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountTheSidePanel_WhenTheToolbarOpensIt()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var viewer = RenderViewer("panel-viewer", new PdfViewerController());
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await ClickAsync(viewer, "Pages and outline");
        await ClickAsync(viewer, "Pages and outline");

        Assert.Equal(["open", "side_panel"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountTheSpread_WhenTheUserChoosesOne()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var viewer = RenderViewer("spread-viewer", new PdfViewerController());
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await viewer.Tb().Menu("Page view").ChooseAsync("Two pages");

        Assert.Equal(["open", "page_spread"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountDarkPages_WhenTheToolbarSwitchesThem()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var viewer = RenderViewer("dark-viewer", new PdfViewerController());
        await Viewer.LoadDocumentAsync(pageCount: 1);

        await ClickAsync(viewer, "Dark pages");

        Assert.Equal(["open", "dark_pages"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountFullScreenOncePropertiesAndAttachments_WhenTheUserOpensThem()
    {
        using var used = Collect<long>("trailblazor.control.used");
        Viewer.Attachments = [new("a", "peaks.csv", null)];
        var viewer = RenderViewer("guide-viewer", new());
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await ClickAsync(viewer, "Full screen");
        await ClickAsync(viewer, "Full screen");
        await ClickAsync(viewer, "Document properties");
        await ClickAsync(viewer, "Pages and outline");
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Attachments");
        await ClickAsync(viewer, "Download peaks.csv");

        Assert.Equal(["open", "enter_full_screen", "properties", "side_panel", "download_attachment"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountLayersAndTheirReset_WhenTheUserChangesThem()
    {
        using var used = Collect<long>("trailblazor.control.used");
        Viewer.Layers = [new("roads", "Roads", true, [])];
        var viewer = RenderViewer("map-viewer", new(), parameters =>
            parameters.Add(component => component.SidePanelOpen, true));
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Layers");
        await viewer.Tb().Tree("Layers").UncheckAsync("Roads");
        await viewer.FindAll("button").Single(button => button.TextContent.Trim() == "Reset layers")
            .ClickAsync(new MouseEventArgs());

        Assert.Equal(["open", "toggle_layer", "reset_layers"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountEachDrawAndDeleteOnce_WhenHandlersDecide()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var controller = new PdfViewerController();
        RenderViewer("review-viewer", controller, parameters => parameters
            .Add(viewer => viewer.OnRegionDrawn, (RegionDrawnArgs args) => controller.CommitDraftAsync(args.Region.Id))
            .Add(viewer => viewer.OnDeleteRequested, (DeleteRequestedArgs _) => { }));
        await Viewer.LoadDocumentAsync(pageCount: 3);
        await controller.SetToolAsync(PdfTool.DrawRectangle);

        var id = await Viewer.SimulateDrawAsync(new PageRect(100, 100, 50, 40));
        await controller.SetToolAsync(PdfTool.Select);
        await Viewer.SimulateDeleteKeyAsync(id);

        Assert.Single(Viewer.Regions);
        Assert.Equal(["open", "draw", "delete"], Actions(used));
    }

    [Fact]
    public async Task WheelZoom_ShouldCountOneUse_WhenTheViewerReportsIt()
    {
        using var used = Collect<long>("trailblazor.control.used");
        RenderViewer("wheel-viewer", new PdfViewerController());
        await Viewer.LoadDocumentAsync(pageCount: 3);

        await Viewer.SimulateWheelZoomAsync();

        Assert.Equal(["open", "zoom"], Actions(used));
    }

    [Fact]
    public async Task Telemetry_ShouldCountNoPageChange_WhenADocumentOpensOnItsInitialPage()
    {
        using var used = Collect<long>("trailblazor.control.used");
        var controller = new PdfViewerController();
        RenderViewer("first-page-viewer", controller, parameters => parameters.Add(viewer => viewer.InitialPage, 2));

        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Equal(["open"], Actions(used));
    }

    [Fact]
    public async Task Load_ShouldBeTimedInASpan_WhenTheDocumentOpens()
    {
        using var duration = Collect<double>("trailblazor.load.duration");
        RenderViewer("span-viewer", new PdfViewerController());

        await Viewer.LoadDocumentAsync(pageCount: 3);

        var span = Single("span-viewer");
        Assert.Equal(("TbPdfViewer load", "load", "succeeded"), (span.OperationName,
            (string?)span.GetTagItem("trailblazor.action"), (string?)span.GetTagItem("trailblazor.outcome")));
        var load = Assert.Single(duration.GetMeasurementSnapshot());
        Assert.Equal(("load", "succeeded"), ((string?)load.Tags["trailblazor.action"],
            (string?)load.Tags["trailblazor.outcome"]));
    }

    [Fact]
    public async Task Load_ShouldCountTheFailureByItsCode_WhenTheDocumentCantOpen()
    {
        using var duration = Collect<double>("trailblazor.load.duration");
        using var failed = Collect<long>("trailblazor.control.failed");
        RenderViewer("failing-viewer", new PdfViewerController());

        await Viewer.FailDocumentAsync(PdfErrorCode.PasswordRequired);

        var failure = Assert.Single(failed.GetMeasurementSnapshot());
        Assert.Equal(("load", "password-required"), ((string?)failure.Tags["trailblazor.action"],
            (string?)failure.Tags["error.type"]));
        var load = Assert.Single(duration.GetMeasurementSnapshot());
        Assert.Equal(("failed", "password-required"), ((string?)load.Tags["trailblazor.outcome"],
            (string?)load.Tags["error.type"]));
        var span = Single("failing-viewer");
        Assert.Equal((ActivityStatusCode.Error, "password-required"), (span.Status,
            (string?)span.GetTagItem("error.type")));
    }

    [Fact]
    public async Task Load_ShouldNotBeTimed_WhenAnotherDocumentReplacesIt()
    {
        using var duration = Collect<double>("trailblazor.load.duration");
        var viewer = RenderViewer("replaced-viewer", new PdfViewerController());

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Single(duration.GetMeasurementSnapshot());
        Assert.Equal(["canceled", "succeeded"], _ended.Where(span => (string?)span.GetTagItem(
            "trailblazor.telemetry_name") == "replaced-viewer").Select(span => (string?)span.GetTagItem(
            "trailblazor.outcome")));
    }

    private Activity Single(string telemetryName) =>
        Assert.Single(_ended, span => (string?)span.GetTagItem("trailblazor.telemetry_name") == telemetryName);

    protected override void Dispose(bool disposing)
    {
        _listener.Dispose();
        base.Dispose(disposing);
    }
}
