using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class PdfViewerScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Regions_ShouldKeepTheBoxTheUserDraws_WhenTheDrawToolIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/regions");
        var viewer = new TbPdfViewerLocator(page);
        await viewer.WaitForReadyAsync();

        await page.Tb().Button("Draw a box").ClickAsync();
        await viewer.WaitForToolAsync(PdfTool.DrawRectangle);
        await viewer.DrawAsync(new PageRect(72, 300, 200, 40));

        await Expect(page.GetByText("3 boxes")).ToBeVisibleAsync();
    }
}
