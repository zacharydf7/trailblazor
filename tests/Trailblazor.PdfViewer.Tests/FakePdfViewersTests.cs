using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>How a test reaches its fake viewers: the fake for its one viewer, or a fake for each of several.</summary>
public class FakePdfViewersTests : BunitContext
{
    public FakePdfViewersTests() => this.AddTrailblazor();

    private static RenderFragment Viewers(params string[] sources) => builder =>
    {
        foreach (var source in sources)
        {
            builder.OpenComponent<TbPdfViewer>(0);
            builder.AddAttribute(1, nameof(TbPdfViewer.Source), PdfSource.FromUrl(source));
            builder.CloseComponent();
        }
    };

    [Fact]
    public async Task AddFakePdfViewer_ShouldActOnTheViewer_WhenTheComponentRendersAfterTheFakeIsTaken()
    {
        var viewer = Services.AddFakePdfViewer();
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf")
            .Add(component => component.Controller, controller));

        await viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Equal(PdfSource.FromUrl("/a.pdf"), viewer.Source);
        Assert.Equal(3, controller.PageCount);
        Assert.Equal(3, Assert.Single(Services.GetRequiredService<FakePdfViewers>().All).PageCount);
    }

    [Fact]
    public void AddFakePdfViewer_ShouldThrow_WhenNoViewerHasRendered()
    {
        var viewer = Services.AddFakePdfViewer();

        var failure = Assert.Throws<InvalidOperationException>(() => viewer.Tool);

        Assert.Equal("No PDF viewer has rendered yet. Render the component first.", failure.Message);
    }

    [Fact]
    public async Task AddFakePdfViewer_ShouldKeepWhatATestSets_WhenItIsSetBeforeTheViewerRenders()
    {
        var viewer = Services.AddFakePdfViewer();
        viewer.DocumentBytes = [1, 2, 3];
        viewer.PageText = ["Trail map"];
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf")
            .Add(component => component.Controller, controller));
        await viewer.LoadDocumentAsync();
        using var copy = new MemoryStream();

        await controller.CopyDocumentToAsync(copy, cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Equal([1, 2, 3], copy.ToArray());
        Assert.Equal(["Trail map"], viewer.PageText);
    }

    [Fact]
    public async Task AddFakePdfViewer_ShouldStartAViewerThatRendersAgainFromTheSettingsBeforeRendering_WhenChanged()
    {
        var viewer = Services.AddFakePdfViewer();
        viewer.PageText = ["before"];
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));
        viewer.PageText = ["after"];
        await DisposeComponentsAsync();

        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/b.pdf"));

        Assert.Equal(["before"], viewer.PageText);
    }

    [Fact]
    public void TbPdfViewer_ShouldSayToAddTheFake_WhenAScriptCallGetsNoAnswerFromLooseInterop()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var failure = Assert.Throws<InvalidOperationException>(() => Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf").Add(component => component.SelectedRegionId, "trailhead")));

        Assert.Contains("call Services.AddFakePdfViewer()", failure.Message);
    }

    [Fact]
    public void AddFakePdfViewer_ShouldThrow_WhenTwoViewersAreOnDisplay()
    {
        var viewer = Services.AddFakePdfViewer();
        Render(Viewers("/a.pdf", "/b.pdf"));

        var failure = Assert.Throws<InvalidOperationException>(() => viewer.Source);

        Assert.Equal("There are 2 PDF viewers on display, so the fake can't tell which one to use. Call "
            + "AddFakePdfViewers() instead, and pick one from All.", failure.Message);
    }

    [Fact]
    public async Task AddFakePdfViewer_ShouldFollowTheViewerOnDisplay_WhenTheComponentRendersAgain()
    {
        var viewer = Services.AddFakePdfViewer();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));
        await DisposeComponentsAsync();

        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/b.pdf"));

        Assert.Equal(PdfSource.FromUrl("/b.pdf"), viewer.Source);
        Assert.False(viewer.IsDisposed);
    }

    [Fact]
    public async Task AddFakePdfViewer_ShouldReadTheLastViewerShown_WhenItHasBeenDisposed()
    {
        var viewer = Services.AddFakePdfViewer();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));

        await DisposeComponentsAsync();

        Assert.True(viewer.IsDisposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => viewer.LoadDocumentAsync());
    }

    [Fact]
    public async Task AddFakePdfViewers_ShouldGiveEachViewerItsOwnFake_WhenAPageHasSeveral()
    {
        var viewers = Services.AddFakePdfViewers();
        Render(Viewers("/a.pdf", "/b.pdf"));

        await viewers.All[1].LoadDocumentAsync(pageCount: 2);

        Assert.Equal([PdfSource.FromUrl("/a.pdf"), PdfSource.FromUrl("/b.pdf")],
            viewers.All.Select(fake => fake.Source));
        Assert.Equal([0, 2], viewers.All.Select(fake => fake.PageCount));
    }
}
