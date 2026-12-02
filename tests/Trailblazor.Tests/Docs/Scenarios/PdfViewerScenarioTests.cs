using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class PdfViewerScenarioTests : BunitContext
{
    public PdfViewerScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Regions_ShouldKeepTheBoxTheUserDraws_WhenTheDrawToolIsChosen()
    {
        // The fake viewer stands in for the browser's, and the test acts through it as a user would.
        var viewer = Services.AddFakePdfViewers();
        var cut = Render<PdfViewerRegionsExample>();
        await viewer.Viewer.LoadDocumentAsync(pageCount: 3);

        await cut.Tb().Button("Draw a box").ClickAsync();
        Assert.Equal(PdfTool.DrawRectangle, viewer.Viewer.Tool);
        await viewer.Viewer.SimulateDrawAsync(new PageRect(72, 300, 200, 40));

        Assert.Contains("3 boxes", cut.Markup);
    }
}
