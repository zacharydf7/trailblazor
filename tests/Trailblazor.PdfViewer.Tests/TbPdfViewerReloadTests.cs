using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Trailblazor.PdfViewer.Server;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>A document that failed to open, and opening one again.</summary>
public sealed class TbPdfViewerReloadTests : BunitContext
{
    private readonly FakeLogCollector _logs = new();
    private readonly PdfViewerController _controller = new();

    public TbPdfViewerReloadTests()
    {
        this.AddTrailblazor();
        Services.AddSingleton<ILogger<TbPdfViewer>>(new FakeLogger<TbPdfViewer>(_logs));
        Services.AddPdfViewerStreams();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private IRenderedComponent<TbPdfViewer> RenderViewer(PdfSource? source) => Render<TbPdfViewer>(parameters =>
        parameters.Add(viewer => viewer.Source, source).Add(viewer => viewer.Controller, _controller)
            .Add(viewer => viewer.TelemetryName, "guide"));

    [Fact]
    public async Task Retry_ShouldOpenTheDocumentAgain_WhenItFailed()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var viewer = RenderViewer("/a.pdf");
        await Viewer.FailDocumentAsync(PdfErrorCode.Network);

        await viewer.Find(".tb-pdf-open-failed [data-part=retry]").ClickAsync(new MouseEventArgs());

        Assert.True(Viewer.IsOpening);
        Assert.Empty(viewer.FindAll(".tb-pdf-open-failed"));
        JSInterop.VerifyFocusAsyncInvoke();
        Assert.Equal(["open", "retry", "open"],
            used.GetMeasurementSnapshot().Select(use => (string?)use.Tags["trailblazor.action"]));
        await Viewer.LoadDocumentAsync(pageCount: 2);
        Assert.Equal(2, _controller.PageCount);
    }

    [Fact]
    public async Task ReloadAsync_ShouldOpenTheSourceAgain_WhenADocumentIsOpen()
    {
        var viewer = RenderViewer("/a.pdf");
        await Viewer.LoadDocumentAsync(pageCount: 5);
        await _controller.GoToPageAsync(3, Xunit.TestContext.Current.CancellationToken);
        viewer.Render(parameters => parameters.Add(component => component.Regions,
            [new PdfRegion("a", 3, new(10, 10, 50, 50))]));

        await _controller.ReloadAsync();

        Assert.True(Viewer.IsOpening);
        Assert.False(_controller.IsDocumentOpen);
        Assert.Equal("Loading…", viewer.Find(".tb-pdf-page-status").TextContent);
        // An app does this to keep the reader's page.
        var turn = _controller.GoToPageAsync(3, Xunit.TestContext.Current.CancellationToken);
        await Viewer.LoadDocumentAsync(pageCount: 6);
        await turn;
        Assert.Equal((3, 6), (_controller.CurrentPage, _controller.PageCount));
        Assert.Equal(["a"], Viewer.Regions.Select(region => region.Id));
    }

    [Fact]
    public async Task ReloadAsync_ShouldDoNothing_WhenThereIsNoSource()
    {
        var viewer = RenderViewer(null);

        await _controller.ReloadAsync();

        Assert.False(Viewer.IsOpening);
        Assert.Equal("No document", viewer.Find(".tb-pdf-page-status").TextContent);
    }

    public static TheoryData<PdfSource, string> Sources => new()
    {
        { PdfSource.FromUrl("/files/a.pdf?token=secret"), "/files/a.pdf: network" },
        { PdfSource.FromUrl("https://user:secret@files.example/a.pdf#secret"), "https://files.example/a.pdf: network" },
        { PdfSource.FromUrl("data:application/pdf;base64,secret"), "a data: URL: network" },
        { PdfSource.FromStream(_ => Task.FromResult<Stream>(new MemoryStream())), "a stream source: network" },
        { PdfSource.FromFileInput(new("secret")), "a chosen file: network" },
    };

    [Theory, MemberData(nameof(Sources), DisableDiscoveryEnumeration = true)]
    public async Task Failure_ShouldBeLoggedWithoutTheUrlsSecrets_WhenTheDocumentCantOpen(PdfSource source, string named)
    {
        RenderViewer(source);

        await Viewer.FailDocumentAsync(PdfErrorCode.Network, "Couldn't fetch secret");

        var warning = Assert.Single(_logs.GetSnapshot());
        Assert.Equal((LogLevel.Warning, 49903), (warning.Level, warning.Id.Id));
        Assert.Contains($"couldn't open {named}.", warning.Message);
        Assert.DoesNotContain("secret", warning.Message);
    }
}
