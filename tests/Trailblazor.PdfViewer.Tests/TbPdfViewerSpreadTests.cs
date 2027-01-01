using AngleSharp.Dom;
using Bunit;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public sealed class TbPdfViewerSpreadTests : BunitContext
{
    private readonly PdfViewerController _controller = new();

    public TbPdfViewerSpreadTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null, int pageCount = 6)
    {
        var viewer = Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(component => component.Source, "/guide.pdf")
                .Add(component => component.Controller, _controller);
            more?.Invoke(parameters);
        });
        await Viewer.LoadDocumentAsync(pageCount);
        return viewer;
    }

    private static TbMenuDriver Menu(IRenderedComponent<TbPdfViewer> viewer) => viewer.Tb().Menu("Page view");

    private static Task ClickAsync(IRenderedComponent<TbPdfViewer> viewer, string button) =>
        viewer.Find($"[aria-label='{button}']").ClickAsync(new());

    private int[] MountedPages => [.. Viewer.Pages.Where(page => page.IsMounted).Select(page => page.Number)];

    [Fact]
    public async Task PageViewMenu_ShouldChangeTheSpreadAndReportIt_WhenTheUserChoosesOne()
    {
        var reported = new List<PdfSpread>();
        var viewer = await OpenAsync(parameters =>
            parameters.Add(component => component.SpreadChanged, (PdfSpread spread) => reported.Add(spread)));

        var items = Menu(viewer).Items();
        var checkedAtFirst = Menu(viewer).IsChecked("One page");
        await Menu(viewer).ChooseAsync("Two pages, separate cover");

        Assert.Equal(["One page", "Two pages", "Two pages, separate cover"], items);
        Assert.True(checkedAtFirst);
        Assert.True(Menu(viewer).IsChecked("Two pages, separate cover"));
        Assert.Equal(PdfSpread.PairsWithCover, Viewer.Spread);
        Assert.Equal([PdfSpread.PairsWithCover], reported);
    }

    [Fact]
    public async Task Spread_ShouldKeepTheUsersChoiceUntilANewValue_WhenTheParentRendersAgain()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.Spread, PdfSpread.Pairs));
        await Menu(viewer).ChooseAsync("One page");

        viewer.Render(parameters => parameters.Add(component => component.Spread, PdfSpread.Pairs));
        var afterSameValue = Viewer.Spread;
        viewer.Render(parameters => parameters.Add(component => component.Spread, PdfSpread.PairsWithCover));

        Assert.Equal(PdfSpread.None, afterSameValue);
        Assert.Equal(PdfSpread.PairsWithCover, Viewer.Spread);
    }

    [Fact]
    public async Task PageViewMenu_ShouldBeOffUntilADocumentOpens_WhenTheViewerFirstRenders()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/guide.pdf"));
        var offAtFirst = viewer.Find("[aria-label='Page view']").HasAttribute("disabled");

        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.True(offAtFirst);
        Assert.False(viewer.Find("[aria-label='Page view']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Toolbar_ShouldLeaveOutThePageView_WhenShowSpreadIsOff()
    {
        var viewer = await OpenAsync(parameters => parameters
            .Add(component => component.ShowSpread, false).Add(component => component.Spread, PdfSpread.Pairs));

        Assert.Empty(viewer.FindAll("[aria-label='Page view']"));
        Assert.Equal(PdfSpread.Pairs, Viewer.Spread);
    }

    [Fact]
    public async Task PageViewMenu_ShouldTakeItsWords_WhenGivenLabels()
    {
        var labels = new PdfViewerLabels
        {
            PageView = "Spreads", OnePage = "Single", TwoPages = "Side by side", TwoPagesWithCover = "As a book",
        };

        var viewer = await OpenAsync(parameters => parameters.Add(component => component.Labels, labels));

        Assert.Equal(["Single", "Side by side", "As a book"], viewer.Tb().Menu("Spreads").Items());
    }

    [Theory]
    [InlineData(PdfSpread.None, "2,3,4,5,6,6", "5,4,3,2,1,1")]
    [InlineData(PdfSpread.Pairs, "3,5,6,6", "4,2,1,1")]
    [InlineData(PdfSpread.PairsWithCover, "2,4,6,6", "5,3,1,1")]
    public async Task ToolbarArrows_ShouldGoASpreadAtATime_WhenPagesAreSideBySide(PdfSpread spread, string next,
        string previous)
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.Spread, spread));
        var pages = new List<int>();

        // The last turn each way is the shortcut's, since the arrow is off at the document's end.
        foreach (var (button, key, turns) in new[] { ("Next page", "N", next), ("Previous page", "P", previous) })
        {
            pages.Clear();
            for (var turn = turns.Split(',').Length; turn > 1; turn--)
            {
                await ClickAsync(viewer, button);
                pages.Add(_controller.CurrentPage);
            }
            await viewer.Tb().Hotkey(key).PressAsync();
            pages.Add(_controller.CurrentPage);

            Assert.Equal(turns, string.Join(',', pages));
        }
    }

    [Fact]
    public async Task NextPageAsync_ShouldWaitForTheDocument_WhenOneIsOpening()
    {
        Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/guide.pdf").Add(component => component.Controller, _controller));

        var turning = _controller.NextPageAsync(Xunit.TestContext.Current.CancellationToken);
        var waited = !turning.IsCompleted;
        await Viewer.LoadDocumentAsync(pageCount: 3);
        await turning;

        Assert.True(waited);
        Assert.Equal(2, _controller.CurrentPage);
        Assert.Equal([nameof(PdfViewerController.NextPageAsync)], Viewer.Commands.Select(command => command.Name));
    }

    [Theory]
    [InlineData(PdfLayout.SinglePage, "3,4")]
    [InlineData(PdfLayout.Continuous, "1,2,3,4,5,6")]
    public async Task FakePages_ShouldBeMountedByTheRow_WhenPagesArePaired(PdfLayout layout, string expected)
    {
        await OpenAsync(parameters => parameters.Add(component => component.Layout, layout)
            .Add(component => component.Spread, PdfSpread.Pairs), pageCount: 8);

        await _controller.GoToPageAsync(3, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(expected, string.Join(',', MountedPages));
        Assert.Equal(layout == PdfLayout.SinglePage ? 2 : 8, Viewer.Pages.Count);
    }

    [Theory]
    [InlineData(PdfLayout.SinglePage, 2)]
    [InlineData(PdfLayout.Continuous, 1)]
    public async Task FakeViewer_ShouldMakeThePageBesideCurrentOnlyInTheSinglePageLayout_WhenShowingSomethingThere(
        PdfLayout layout, int expected)
    {
        Viewer.PageText = ["", "Pine Hollow"];
        await OpenAsync(parameters => parameters.Add(component => component.Layout, layout)
            .Add(component => component.Spread, PdfSpread.Pairs)
            .Add(component => component.Regions, [new PdfRegion("beside", 2, new(10, 10, 50, 50))]));

        await _controller.SearchAsync("Pine", cancellationToken: Xunit.TestContext.Current.CancellationToken);
        var afterMatch = _controller.CurrentPage;
        await _controller.GoToPageAsync(1, Xunit.TestContext.Current.CancellationToken);
        await _controller.ScrollRegionIntoViewAsync("beside", Xunit.TestContext.Current.CancellationToken);

        Assert.Equal((expected, expected), (afterMatch, _controller.CurrentPage));
    }

    [Fact]
    public async Task SimulateScrollToPageAsync_ShouldMakeTheFirstPageOfThePairCurrent_WhenPagesArePaired()
    {
        await OpenAsync(parameters => parameters.Add(component => component.Spread, PdfSpread.Pairs));

        await Viewer.SimulateScrollToPageAsync(2);
        var besideTheCurrentOne = _controller.CurrentPage;
        await Viewer.SimulateScrollToPageAsync(4);

        Assert.Equal((1, 3), (besideTheCurrentOne, _controller.CurrentPage));
    }
}
