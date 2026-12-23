using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class PdfViewerExampleTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CheckValuesExample_ShouldFollowEachWay_WhenAFieldOrItsValueOnThePageIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/checking-values");
        var viewer = new TbPdfViewerLocator(page);
        await viewer.WaitForReadyAsync();

        await Field("Supplier").FocusAsync();
        await Expect(viewer.Region("supplier")).ToHaveAttributeAsync("aria-selected", "true");
        await viewer.ClickRegionAsync("total");

        await Expect(Field("Total due")).ToBeFocusedAsync();
        await Expect(viewer.Region("total")).ToHaveAttributeAsync("aria-selected", "true");

        ILocator Field(string label) => page.GetByRole(AriaRole.Textbox, new() { Name = label });
    }

    // The fake viewer answers at once, so only a browser shows whether the form renders while the script is asked.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CommentsExample_ShouldAskForTheCommentAndKeepThePart_WhenOneIsDrawn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/pdf-viewer/comments");
        var viewer = new TbPdfViewerLocator(page);
        await viewer.WaitForReadyAsync();
        var start = page.Tb().Button("Comment on a part");
        await start.ClickAsync();
        await viewer.WaitForToolAsync(PdfTool.DrawRectangle);

        await viewer.DrawAsync(new PageRect(66, 250, 300, 40));
        await Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Comment" })).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Name the forecast's web site");
        await page.GetByRole(AriaRole.Button, new() { Name = "Post" }).ClickAsync();

        await Expect(viewer.Selected).ToHaveAccessibleNameAsync("You: Name the forecast's web site");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Comment on a part" })).ToBeFocusedAsync();
    }
}
