using AngleSharp.Dom;
using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.PdfViewer;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs;

public class PdfViewerExampleTests : DocsTest
{
    private readonly FakePdfViewer _viewer;

    public PdfViewerExampleTests() => _viewer = Services.AddFakePdfViewer();

    [Fact]
    public async Task CheckValuesExample_ShouldSelectWhereTheValueCameFrom_WhenItsFieldGetsFocus()
    {
        var cut = Render<PdfViewerCheckValuesExample>();
        await _viewer.LoadDocumentAsync();

        await cut.Tb().TextField("Total due").Element.TriggerEventAsync("ontbfocusenter",
            new FieldFocusEventArgs { CrossesField = true });

        Assert.Equal(["total"], _viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task CheckValuesExample_ShouldMoveToTheField_WhenItsValueIsChosenOnThePage()
    {
        var cut = Render<PdfViewerCheckValuesExample>();
        await _viewer.LoadDocumentAsync();

        await _viewer.SimulateClickAsync("due");

        var focused = JSInterop.VerifyFocusAsyncInvoke().Arguments[0];
        focused.ShouldBeElementReferenceTo(Input(cut, "Due"));
    }

    [Fact]
    public async Task SigningExample_ShouldLetTheContractBeSent_WhenEachSignerHasASignature()
    {
        var cut = Render<PdfViewerSigningExample>();
        await _viewer.LoadDocumentAsync();
        Assert.Equal("Still needs a place to sign: Renter.", Status(cut));

        await cut.Tb().Button("Add signature").ClickAsync();
        Assert.Equal("Renter signature", Assert.Single(_viewer.Regions, region =>
            _viewer.SelectedRegionIds.Contains(region.Id)).Label);
        Assert.Equal("Everyone has a place to sign.", Status(cut));
        await cut.Tb().Button("Send").ClickAsync();

        Assert.Equal("Sent, with 3 places to fill in.", Status(cut));
        Assert.True(_viewer.ReadOnly);
    }

    [Fact]
    public void SigningExample_ShouldAddNoPlaces_WhenTheDocumentHasNotOpened()
    {
        var cut = Render<PdfViewerSigningExample>();

        Assert.True(cut.Tb().Button("Add signature").IsDisabled);
        Assert.True(cut.Tb().Button("Add date").IsDisabled);
    }

    [Fact]
    public async Task SigningExample_ShouldAskForAPlaceToSign_WhenASignersPlaceIsDeleted()
    {
        var cut = Render<PdfViewerSigningExample>();
        await _viewer.LoadDocumentAsync();

        await _viewer.SimulateDeleteKeyAsync(_viewer.Regions.Single(region => region.Label == "Owner signature").Id);

        Assert.Equal("Still needs a place to sign: Owner and Renter.", Status(cut));
    }

    [Fact]
    public async Task CommentsExample_ShouldKeepTheDrawnPart_WhenItsCommentIsPosted()
    {
        var cut = Render<PdfViewerCommentsExample>();
        await _viewer.LoadDocumentAsync(pageCount: 3);
        await cut.Tb().Button("Comment on a part").ClickAsync();

        var drawing = _viewer.SimulateDrawAsync(new PageRect(72, 300, 200, 40));
        await cut.Tb().TextField("Comment").EnterAsync("Say how long this takes");
        await cut.Tb().Button("Post").ClickAsync();
        var id = await drawing;

        Assert.Contains("Say how long this takes", cut.Markup);
        Assert.Equal([id], _viewer.SelectedRegionIds);
        Assert.Equal(PdfTool.Select, _viewer.Tool);
    }

    [Fact]
    public async Task CommentsExample_ShouldKeepTheDraftAndSayWhy_WhenABlankCommentIsPosted()
    {
        var cut = Render<PdfViewerCommentsExample>();
        await _viewer.LoadDocumentAsync(pageCount: 3);
        await cut.Tb().Button("Comment on a part").ClickAsync();

        var drawing = _viewer.SimulateDrawAsync(new PageRect(72, 300, 200, 40));
        await cut.Tb().Button("Post").ClickAsync();

        Assert.Equal("Write a comment, or discard it.", cut.Tb().TextField("Comment").Error);
        Assert.Single(_viewer.Drafts);
        await cut.Tb().Button("Discard").ClickAsync();
        await drawing;
    }

    [Fact]
    public async Task CommentsExample_ShouldTakeAwayThePart_WhenItsCommentIsDiscardedOrResolved()
    {
        var cut = Render<PdfViewerCommentsExample>();
        await _viewer.LoadDocumentAsync(pageCount: 3);
        await cut.Tb().Button("Comment on a part").ClickAsync();

        var drawing = _viewer.SimulateDrawAsync(new PageRect(72, 300, 200, 40));
        await cut.Tb().Button("Discard").ClickAsync();
        await drawing;
        await cut.Tb().Button("Resolve: Is the fire road still closed?").ClickAsync();

        Assert.Equal(["spring"], _viewer.Regions.Select(region => region.Id));
        Assert.Empty(_viewer.Drafts);
    }

    private static IElement Input(IRenderedComponent<PdfViewerCheckValuesExample> cut, string label) =>
        cut.Tb().TextField(label).Element.QuerySelector("input")!;

    private static string Status(IRenderedComponent<PdfViewerSigningExample> cut) =>
        cut.Find("[role=status]").TextContent.Trim();
}
