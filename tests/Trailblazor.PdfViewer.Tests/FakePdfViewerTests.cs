using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public class FakePdfViewerTests : BunitContext
{
    private static readonly PdfRegion Region = new("region", 1, new PageRect(50, 50, 150, 80));

    public FakePdfViewerTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    /// <summary>
    /// An application page that owns its regions, writes the user's changes into them, and records every event its
    /// viewer raises.
    /// </summary>
    private sealed class ApplicationPage : ComponentBase
    {
        public List<PdfRegion> Regions { get; } = [];

        public List<object> Events { get; } = [];

        public PdfViewerController Controller { get; } = new();

        /// <summary>Completes the drawn-region handler, keeping the region when given true.</summary>
        public TaskCompletionSource<bool> Keep { get; } = new();

        [Parameter] public PdfViewerOptions? Options { get; set; }

        [Parameter] public bool ReadOnly { get; set; }

        [Parameter] public bool ConfirmDraw { get; set; }

        [Parameter] public bool ConfirmDelete { get; set; }

        [Parameter] public PdfLayout Layout { get; set; }

        [Parameter] public PdfViewerLabels Labels { get; set; } = new();

        public void Refresh() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbPdfViewer>(0);
            builder.AddComponentParameter(1, nameof(TbPdfViewer.Source), (PdfSource?)"/a.pdf");
            builder.AddComponentParameter(2, nameof(TbPdfViewer.Regions), Regions);
            builder.AddComponentParameter(3, nameof(TbPdfViewer.Controller), Controller);
            builder.AddComponentParameter(4, nameof(TbPdfViewer.Options), Options);
            builder.AddComponentParameter(5, nameof(TbPdfViewer.ReadOnly), ReadOnly);
            builder.AddComponentParameter(12, nameof(TbPdfViewer.Layout), Layout);
            builder.AddComponentParameter(30, nameof(TbPdfViewer.Labels), Labels);
            builder.AddComponentParameter(6, nameof(TbPdfViewer.OnRegionsChanged),
                EventCallback.Factory.Create<RegionsChangedArgs>(this, ApplyUserChanges));
            builder.AddComponentParameter(7, nameof(TbPdfViewer.OnSelectionChanged),
                EventCallback.Factory.Create<SelectionChangedArgs>(this, Events.Add));
            builder.AddComponentParameter(8, nameof(TbPdfViewer.OnDocumentLoaded),
                EventCallback.Factory.Create<DocumentLoadedArgs>(this, Events.Add));
            builder.AddComponentParameter(9, nameof(TbPdfViewer.OnPageChanged),
                EventCallback.Factory.Create<int>(this, page => Events.Add(page)));
            if (ConfirmDraw)
            {
                builder.AddComponentParameter(10, nameof(TbPdfViewer.OnRegionDrawn),
                    EventCallback.Factory.Create<RegionDrawnArgs>(this, KeepIfConfirmedAsync));
            }
            if (ConfirmDelete)
            {
                builder.AddComponentParameter(11, nameof(TbPdfViewer.OnDeleteRequested),
                    EventCallback.Factory.Create<DeleteRequestedArgs>(this, Events.Add));
            }
            builder.AddComponentParameter(13, nameof(TbPdfViewer.OnSearchChanged),
                EventCallback.Factory.Create<PdfSearchResult>(this, Events.Add));
            builder.CloseComponent();
        }

        private void ApplyUserChanges(RegionsChangedArgs args)
        {
            Events.Add(args);
            Regions.AddRange(args.Added);
            foreach (var update in args.Updated)
            {
                Regions[Regions.FindIndex(region => region.Id == update.Region.Id)] = update.Region;
            }
            Regions.RemoveAll(region => args.Removed.Any(removed => removed.Id == region.Id));
        }

        private async Task KeepIfConfirmedAsync(RegionDrawnArgs args)
        {
            if (await Keep.Task)
            {
                Regions.Add(args.Region);
            }
        }
    }

    private FakePdfViewer Viewer { get; }

    /// <summary>Renders the page with its regions, then lets the fake finish opening a three-page document.</summary>
    private async Task<IRenderedComponent<ApplicationPage>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<ApplicationPage>>? parameters = null,
        params PdfRegion[] regions)
    {
        var page = await RenderWithRegionsAsync(parameters, regions);
        await Viewer.LoadDocumentAsync(pageCount: 3);
        return page;
    }

    /// <summary>Renders the page with its regions while its document is still opening.</summary>
    private Task<IRenderedComponent<ApplicationPage>> RenderWithRegionsAsync(params PdfRegion[] regions) =>
        RenderWithRegionsAsync(null, regions);

    private async Task<IRenderedComponent<ApplicationPage>> RenderWithRegionsAsync(
        Action<ComponentParameterCollectionBuilder<ApplicationPage>>? parameters, PdfRegion[] regions)
    {
        var page = Render<ApplicationPage>(builder => parameters?.Invoke(builder));
        page.Instance.Regions.AddRange(regions);
        await page.InvokeAsync(page.Instance.Refresh);
        return page;
    }

    private static Task DrawHeadingsAsync(IRenderedComponent<ApplicationPage> page) =>
        page.Instance.Controller.SetToolAsync(PdfTool.DrawRectangle, new PdfDrawDefaults { Kind = "heading" });

    [Fact]
    public async Task LoadDocumentAsync_ShouldRaiseDocumentLoaded_WhenSourceIsOpening()
    {
        var page = Render<ApplicationPage>();
        Assert.True(Viewer.IsOpening);

        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Equal(new DocumentLoadedArgs(3), Assert.Single(page.Instance.Events));
        Assert.Equal((3, 1), (page.Instance.Controller.PageCount, page.Instance.Controller.CurrentPage));
    }

    [Fact]
    public async Task LoadDocumentAsync_ShouldThrow_WhenNoSourceIsOpening()
    {
        await OpenAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.LoadDocumentAsync());
    }

    [Fact]
    public async Task FailDocumentAsync_ShouldReportClosedDocument_WhenSourceIsOpening()
    {
        var errors = new List<PdfError>();
        Render<TbPdfViewer>(parameters => parameters
            .Add(viewer => viewer.Source, "/a.pdf")
            .Add(viewer => viewer.OnError, errors.Add));

        await Viewer.FailDocumentAsync(PdfErrorCode.Network);

        Assert.Equal(PdfErrorCode.Network, Assert.Single(errors).Code);
        Assert.True(errors[0].DocumentClosed);
    }

    [Fact]
    public async Task ReportErrorAsync_ShouldReportErrorAndKeepDocumentOpen_WhenDocumentIsOpen()
    {
        var errors = new List<PdfError>();
        Render<TbPdfViewer>(parameters => parameters
            .Add(viewer => viewer.Source, "/a.pdf")
            .Add(viewer => viewer.OnError, errors.Add));
        await Viewer.LoadDocumentAsync();

        await Viewer.ReportErrorAsync();

        Assert.Equal((PdfErrorCode.Render, false), (Assert.Single(errors).Code, errors[0].DocumentClosed));
        Assert.True(Viewer.IsDocumentOpen);
    }

    [Fact]
    public async Task GoToPageAsync_ShouldOpenOnRequestedPage_WhenIssuedWhileDocumentIsOpening()
    {
        var page = Render<ApplicationPage>();
        var turning = page.Instance.Controller.GoToPageAsync(2, Xunit.TestContext.Current.CancellationToken);

        await Viewer.LoadDocumentAsync(pageCount: 3);
        await turning;

        Assert.Equal([new DocumentLoadedArgs(3), 2], page.Instance.Events);
        Assert.Equal(2, Viewer.CurrentPage);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldReportRegionWithToolKind_WhenNothingDecidesOnDrawnRegions()
    {
        var page = await OpenAsync();
        await DrawHeadingsAsync(page);

        var id = await Viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40));

        var changed = Assert.IsType<RegionsChangedArgs>(Assert.Single(page.Instance.Events.Skip(1)));
        var added = Assert.Single(changed.Added);
        Assert.Equal((id, "heading", 1), (added.Id, added.Kind, added.Page));
        Assert.Equal(new PageRect(10, 20, 100, 40), added.Rect);
        Assert.Equal(added, Assert.Single(Viewer.Regions));
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldReportAddAndSelectionTogether_WhenSelectOnCreateIsOn()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.Options, new() { SelectOnCreate = true }));
        await DrawHeadingsAsync(page);

        var id = await Viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40));

        // One notification carries both, with the sequence of the later change.
        var events = page.Instance.Events.Skip(1).ToList();
        Assert.Equal(2, events.Count);
        Assert.Equal(2, Assert.IsType<RegionsChangedArgs>(events[0]).Sequence);
        Assert.Equal(new SelectionChangedArgs(2, ChangeOrigin.User, id, 1), events[1]);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldRoundRectangle_WhenRoundCoordinatesIsOn()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.Options, new() { RoundCoordinates = true }));
        await DrawHeadingsAsync(page);

        await Viewer.SimulateDrawAsync(new PageRect(10.4, 20.6, 100.2, 40.3));

        Assert.Equal(new PageRect(10, 21, 101, 40), Assert.Single(Viewer.Regions).Rect);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldHoldDraftUntilHandlerKeepsIt_WhenHandlerDecides()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.ConfirmDraw, true));
        await DrawHeadingsAsync(page);

        var drawing = Viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40));
        page.WaitForAssertion(() => Assert.Single(Viewer.Drafts));
        var whileWaiting = Viewer.Regions.Count;
        page.Instance.Keep.SetResult(true);
        var id = await drawing;

        Assert.Equal(0, whileWaiting);
        Assert.Equal(id, Assert.Single(Viewer.Regions).Id);
        Assert.Empty(Viewer.Drafts);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldDiscardDraft_WhenHandlerFinishesWithoutKeepingIt()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.ConfirmDraw, true));
        await DrawHeadingsAsync(page);
        page.Instance.Keep.SetResult(false);

        await Viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40));

        Assert.Empty(Viewer.Drafts);
        Assert.Empty(Viewer.Regions);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldThrow_WhenViewerIsReadOnly()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.ReadOnly, true));
        await DrawHeadingsAsync(page);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40)));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldSelectThenReportMove_WhenRegionIsDragged()
    {
        var page = await OpenAsync(regions: Region);
        var moved = new PageRect(90, 70, 150, 80);

        await Viewer.SimulateEditAsync("region", moved, EditGesture.Move);

        var events = page.Instance.Events.Skip(1).ToList();
        Assert.Equal(new SelectionChangedArgs(2, ChangeOrigin.User, "region", 1), events[0]);
        var update = Assert.Single(Assert.IsType<RegionsChangedArgs>(events[1]).Updated);
        Assert.Equal((moved, EditGesture.Move), (update.Region.Rect, update.Gesture));
        Assert.Equal(moved, Assert.Single(page.Instance.Regions).Rect);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldThrow_WhenDrawStartsOnRegion()
    {
        var page = await OpenAsync(regions: Region);
        await DrawHeadingsAsync(page);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateDrawAsync(new PageRect(60, 60, 100, 40)));

        Assert.Contains("region", exception.Message);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldDraw_WhenDrawStartsOnDecorativeRegion()
    {
        var page = await OpenAsync(regions: Region with { Decorative = true });
        await DrawHeadingsAsync(page);

        await Viewer.SimulateDrawAsync(new PageRect(60, 60, 100, 40));

        Assert.Equal(2, page.Instance.Regions.Count);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldNotSelectTheRegion_WhenTheAppKeepsItAsDecorative()
    {
        var page = await OpenAsync(parameters => parameters
            .Add(p => p.Options, new() { SelectOnCreate = true }).Add(p => p.ConfirmDraw, true));
        await DrawHeadingsAsync(page);
        var drawing = Viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40));
        page.WaitForAssertion(() => Assert.Single(Viewer.Drafts));

        page.Instance.Regions.Add(Viewer.Drafts[0] with { Decorative = true });
        await page.InvokeAsync(page.Instance.Refresh);
        page.Instance.Keep.SetResult(false);
        await drawing;

        Assert.True(Assert.Single(Viewer.Regions).Decorative);
        Assert.Empty(Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SimulateClickAsync_ShouldThrow_WhenRegionIsDecorative()
    {
        await OpenAsync(regions: Region with { Decorative = true });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulateClickAsync("region"));

        Assert.Contains("is decorative", exception.Message);
    }

    [Fact]
    public async Task SimulateDrawAsync_ShouldDrawOverRegion_WhenDrawOverRegionsIsOn()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.Options, new() { DrawOverRegions = true }),
            Region);
        await DrawHeadingsAsync(page);

        await Viewer.SimulateDrawAsync(new PageRect(60, 60, 100, 40));

        Assert.Equal(2, Viewer.Regions.Count);
    }

    [Fact]
    public async Task SimulateDragRegionByAsync_ShouldReportMoveByTheDistance_WhenCalled()
    {
        var page = await OpenAsync(regions: Region);
        var before = Assert.Single(page.Instance.Regions).Rect;

        await Viewer.SimulateDragRegionByAsync("region", 30, 20);

        var update = Assert.Single(page.Instance.Events.OfType<RegionsChangedArgs>().Single().Updated);
        Assert.Equal((before with { X = before.X + 30, Y = before.Y + 20 }, EditGesture.Move),
            (update.Region.Rect, update.Gesture));
    }

    [Fact]
    public async Task SimulateDragRegionByAsync_ShouldStopAtThePageEdge_WhenTheDistanceGoesPastIt()
    {
        var page = await OpenAsync(regions: Region);

        await Viewer.SimulateDragRegionByAsync("region", 10000, -10000);

        Assert.Equal(new PageRect(Viewer.PageWidth - 150, 0, 150, 80), Assert.Single(page.Instance.Regions).Rect);
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldMoveRegion_WhenDrawToolIsActive()
    {
        var page = await OpenAsync(regions: Region);
        await DrawHeadingsAsync(page);
        var moved = new PageRect(90, 70, 150, 80);

        await Viewer.SimulateEditAsync("region", moved, EditGesture.Move);

        Assert.Equal(moved, Assert.Single(page.Instance.Regions).Rect);
        Assert.Equal(["region"], Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SimulateClickAsync_ShouldClearSelection_WhenEmptyPageIsClickedWithDrawTool()
    {
        var page = await OpenAsync(regions: Region);
        await Viewer.SimulateClickAsync("region");
        await DrawHeadingsAsync(page);

        await Viewer.SimulateClickAsync(null);

        Assert.Empty(Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenResizingWithDrawTool()
    {
        var page = await OpenAsync(regions: Region);
        await Viewer.SimulateClickAsync("region");
        await DrawHeadingsAsync(page);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(50, 50, 200, 80), EditGesture.Resize));
    }

    [Fact]
    public async Task SimulateClickAsync_ShouldThrow_WhenDrawToolDrawsOverRegions()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.Options, new() { DrawOverRegions = true }),
            Region);
        await DrawHeadingsAsync(page);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulateClickAsync("region"));
    }

    [Fact]
    public async Task SimulateKeys_ShouldActOnTheRegion_WhenDrawToolDrawsOverRegions()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.Options, new() { DrawOverRegions = true }),
            Region);
        await DrawHeadingsAsync(page);

        await Viewer.SimulateSelectKeyAsync("region");
        Assert.Equal(["region"], Viewer.SelectedRegionIds);
        Assert.Equal(ChangeOrigin.User, page.Instance.Events.OfType<SelectionChangedArgs>().Last().Origin);
        await Viewer.SimulateEditAsync("region", new PageRect(51, 50, 150, 80), EditGesture.Nudge);
        Assert.Equal(new PageRect(51, 50, 150, 80), Viewer.Regions.Single().Rect);
        await Viewer.SimulateDeleteKeyAsync("region");
        Assert.Empty(Viewer.Regions);
    }

    [Fact]
    public async Task SimulateKeys_ShouldThrow_WhenToolIsNone()
    {
        var page = await OpenAsync(regions: Region);
        await page.Instance.Controller.SetToolAsync(PdfTool.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulateSelectKeyAsync("region"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulateDeleteKeyAsync("region"));
    }

    [Fact]
    public async Task SimulatePressOutsideAsync_ShouldClearSelection_WhenClearSelectionOnOutsidePressIsOn()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.Options,
            new() { ClearSelectionOnOutsidePress = true }), Region);
        await Viewer.SimulateClickAsync("region");

        await Viewer.SimulatePressOutsideAsync();

        Assert.Empty(Viewer.SelectedRegionIds);
        Assert.Equal(new SelectionChangedArgs(3, ChangeOrigin.User, null, 0), page.Instance.Events.Last());
    }

    [Fact]
    public async Task SimulatePressOutsideAsync_ShouldKeepSelection_WhenClearSelectionOnOutsidePressIsOff()
    {
        await OpenAsync(regions: Region);
        await Viewer.SimulateClickAsync("region");

        await Viewer.SimulatePressOutsideAsync();

        Assert.Equal(["region"], Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenResizingRegionThatIsNotSelected()
    {
        await OpenAsync(regions: Region);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(50, 50, 200, 80), EditGesture.Resize));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenMoveChangesSize()
    {
        await OpenAsync(regions: Region);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(90, 70, 100, 80), EditGesture.Move));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenRectangleLeavesPage()
    {
        await OpenAsync(regions: Region);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(500, 70, 150, 80), EditGesture.Move));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenNudgingWithKeyboardEditingOff()
    {
        await OpenAsync(parameters => parameters.Add(p => p.Options, new() { KeyboardEditing = false }), Region);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(51, 50, 150, 80), EditGesture.Nudge));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenRegionIsLocked()
    {
        await OpenAsync(regions: Region with { Locked = true });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(90, 70, 150, 80), EditGesture.Move));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenRegionIsOnAnotherPage()
    {
        await OpenAsync(parameters => parameters.Add(page => page.Layout, PdfLayout.SinglePage),
            Region with { Page = 2 });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(90, 70, 150, 80), EditGesture.Move));
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldThrow_WhenRegionIsOnPageThatIsNotMounted()
    {
        await OpenAsync(regions: Region with { Page = 3 });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Viewer.SimulateEditAsync("region", new PageRect(90, 70, 150, 80), EditGesture.Move));

        Assert.Contains("isn't mounted", exception.Message);
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldMoveRegion_WhenRegionIsOnMountedPageNextToCurrentOne()
    {
        var page = await OpenAsync(regions: Region with { Page = 2 });

        await Viewer.SimulateEditAsync("region", new PageRect(90, 70, 150, 80), EditGesture.Move);

        Assert.Equal(new PageRect(90, 70, 150, 80), Assert.Single(page.Instance.Regions).Rect);
    }

    [Fact]
    public async Task Layout_ShouldBeContinuous_WhenLeftUnset()
    {
        await OpenAsync();

        Assert.Equal(PdfLayout.Continuous, Viewer.Layout);
    }

    [Fact]
    public async Task Layout_ShouldReachFakeAndKeepCurrentPage_WhenChangedWhileDocumentIsOpen()
    {
        var page = await OpenAsync();
        await page.Instance.Controller.GoToPageAsync(2, Xunit.TestContext.Current.CancellationToken);

        page.Render(parameters => parameters.Add(component => component.Layout, PdfLayout.SinglePage));

        Assert.Equal((PdfLayout.SinglePage, 2), (Viewer.Layout, Viewer.CurrentPage));
    }

    [Fact]
    public async Task Pages_ShouldBeGroupForEveryPageNamedWithItsPlace_WhenLayoutIsContinuous()
    {
        await OpenAsync();

        Assert.Equal(
            [new FakePdfPage(1, "Page 1 of 3", true), new(2, "Page 2 of 3", true), new(3, "Page 3 of 3", false)],
            Viewer.Pages);
    }

    [Fact]
    public async Task Pages_ShouldBeOnlyCurrentPage_WhenLayoutIsSinglePage()
    {
        var page = await OpenAsync(parameters => parameters.Add(component => component.Layout, PdfLayout.SinglePage));

        await page.Instance.Controller.GoToPageAsync(3, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal([new FakePdfPage(3, "Page 3 of 3", true)], Viewer.Pages);
    }

    [Fact]
    public async Task Pages_ShouldBeNamedWithThePageLabel_WhenTheAppGivesOne()
    {
        await OpenAsync(parameters => parameters.Add(page => page.Labels, new PdfViewerLabels { PageOf = "{0}/{1}" }));

        Assert.Equal("1/3", Viewer.Pages[0].Name);
    }

    [Fact]
    public async Task SimulateWheelZoomAsync_ShouldThrow_WhenWheelZoomIsOff()
    {
        await OpenAsync(parameters => parameters.Add(page => page.Options, new PdfViewerOptions { WheelZoom = false }));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulateWheelZoomAsync());
    }

    [Fact]
    public void Pages_ShouldBeEmpty_WhenNoDocumentIsOpen()
    {
        Render<ApplicationPage>();

        Assert.Empty(Viewer.Pages);
    }

    [Fact]
    public async Task SimulateScrollToPageAsync_ShouldMakePageCurrentAndMountItsNeighbors_WhenLayoutIsContinuous()
    {
        var page = await OpenAsync();

        await Viewer.SimulateScrollToPageAsync(3);

        Assert.Equal(3, page.Instance.Controller.CurrentPage);
        Assert.Equal(3, page.Instance.Events[^1]);
        Assert.Equal([2, 3], Viewer.Pages.Where(each => each.IsMounted).Select(each => each.Number));
    }

    [Fact]
    public async Task SimulateScrollToPageAsync_ShouldThrow_WhenLayoutIsSinglePage()
    {
        await OpenAsync(parameters => parameters.Add(component => component.Layout, PdfLayout.SinglePage));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Viewer.SimulateScrollToPageAsync(2));
    }

    [Fact]
    public async Task ScrollRegionIntoViewAsync_ShouldMakeRegionsPageCurrent_WhenPageIsNotMounted()
    {
        var page = await OpenAsync(regions: Region with { Page = 3 });
        Assert.False(Viewer.Pages[2].IsMounted);

        await page.Instance.Controller.ScrollRegionIntoViewAsync("region", Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(3, page.Instance.Controller.CurrentPage);
        Assert.Equal([new DocumentLoadedArgs(3), 3], page.Instance.Events);
        Assert.True(Viewer.Pages[2].IsMounted);
    }

    [Fact]
    public async Task ScrollRegionIntoViewAsync_ShouldKeepCurrentPage_WhenRegionsPageIsMounted()
    {
        var page = await OpenAsync(regions: Region with { Page = 2 });

        await page.Instance.Controller.ScrollRegionIntoViewAsync("region", Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(1, page.Instance.Controller.CurrentPage);
        Assert.Equal([new DocumentLoadedArgs(3)], page.Instance.Events);
    }

    [Fact]
    public async Task SimulateClickAsync_ShouldSelectRegionThenClearSelection_WhenRegionThenEmptyPageIsClicked()
    {
        var page = await OpenAsync(regions: Region);

        await Viewer.SimulateClickAsync("region");
        await Viewer.SimulateClickAsync(null);

        Assert.Equal(
            [
                new SelectionChangedArgs(2, ChangeOrigin.User, "region", 1),
                new SelectionChangedArgs(3, ChangeOrigin.User, null, 0),
            ],
            page.Instance.Events.Skip(1));
    }

    [Fact]
    public async Task SimulateDeleteKeyAsync_ShouldRemoveRegionAndClearSelectionTogether_WhenNothingDecides()
    {
        var page = await OpenAsync(regions: Region);
        await Viewer.SimulateClickAsync("region");

        await Viewer.SimulateDeleteKeyAsync("region");

        var events = page.Instance.Events.Skip(2).ToList();
        Assert.Equal(new RegionsChangedArgs(4, [], [], [Region]), events[0], new RegionsChangedComparer());
        Assert.Equal(new SelectionChangedArgs(4, ChangeOrigin.User, null, 0), events[1]);
        Assert.Empty(page.Instance.Regions);
    }

    [Fact]
    public async Task SimulateDeleteKeyAsync_ShouldOnlyAskHandler_WhenDeleteRequestsAreHandled()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.ConfirmDelete, true), Region);

        await Viewer.SimulateDeleteKeyAsync("region");

        Assert.Equal(new DeleteRequestedArgs(Region), page.Instance.Events.OfType<DeleteRequestedArgs>().Single());
        Assert.Single(Viewer.Regions);
    }

    [Fact]
    public async Task SimulateDeleteKeyAsync_ShouldNeitherSelectNorDelete_WhenRegionIsLocked()
    {
        await OpenAsync(regions: Region with { Locked = true });

        await Viewer.SimulateDeleteKeyAsync("region");

        Assert.Empty(Viewer.SelectedRegionIds);
        Assert.Single(Viewer.Regions);
    }

    [Fact]
    public async Task SimulateDeleteKeyAsync_ShouldSelectFocusedRegion_WhenSelectOnFocusIsOn()
    {
        await OpenAsync(parameters => parameters.Add(p => p.Options, new() { SelectOnFocus = true }),
            Region with { Locked = true });

        await Viewer.SimulateDeleteKeyAsync("region");

        Assert.Equal(["region"], Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SimulateEditAsync_ShouldKeepSelection_WhenNudgingOneOfSeveralSelectedRegions()
    {
        var other = Region with { Id = "other", Rect = new PageRect(300, 300, 50, 50) };
        var page = await OpenAsync(regions: [Region, other]);
        await page.Instance.Controller.SelectRegionsAsync(["region", "other"]);

        await Viewer.SimulateEditAsync("region", new PageRect(51, 50, 150, 80), EditGesture.Nudge);

        Assert.Equal(["region", "other"], Viewer.SelectedRegionIds);
    }

    [Fact]
    public void KeyboardScope_ShouldReachFake_WhenComponentSendsIt()
    {
        var scope = new ElementReference("panel");

        Render<TbPdfViewer>(parameters => parameters.Add(viewer => viewer.KeyboardScope, scope));

        Assert.Equal("panel", Viewer.KeyboardScope?.Id);
    }

    [Fact]
    public async Task MoveRegionByAsync_ShouldFail_WhenRegionIdIsUnknown()
    {
        var page = await OpenAsync();

        await Assert.ThrowsAsync<JSException>(() => page.Instance.Controller.MoveRegionByAsync("missing", 1, 0));
    }

    [Fact]
    public async Task MoveRegionByAsync_ShouldWaitForDocument_WhenIssuedWhileOpening()
    {
        var page = await RenderWithRegionsAsync(Region);

        var moving = page.Instance.Controller.MoveRegionByAsync("region", 10, 0);
        var movedBeforeLoad = moving.IsCompleted;
        await Viewer.LoadDocumentAsync(pageCount: 3);
        await moving;

        Assert.False(movedBeforeLoad);
        Assert.Equal(new PageRect(60, 50, 150, 80), Assert.Single(Viewer.Regions).Rect);
    }

    [Fact]
    public async Task GetPageInfoAsync_ShouldWaitForDocument_WhenIssuedWhileOpening()
    {
        var page = Render<ApplicationPage>();

        var info = page.Instance.Controller.GetPageInfoAsync(2, Xunit.TestContext.Current.CancellationToken);
        var answeredBeforeLoad = info.IsCompleted;
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.False(answeredBeforeLoad);
        Assert.Equal(new PageInfo(2, null, 612, 792, PageRotation.None), await info);
    }

    [Fact]
    public async Task CopyDocumentToAsync_ShouldThrow_WhenDocumentExceedsMaximumSize()
    {
        var page = await OpenAsync();
        Viewer.DocumentBytes = new byte[10];
        using var destination = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            page.Instance.Controller.CopyDocumentToAsync(destination, maximumSize: 5,
                cancellationToken: Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetPageInfoAsync_ShouldFail_WhenPageIsOutOfRange()
    {
        var page = await OpenAsync();

        await Assert.ThrowsAsync<JSException>(() =>
            page.Instance.Controller.GetPageInfoAsync(4, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ScrollRegionIntoViewAsync_ShouldOpenOnRegionsPage_WhenIssuedWhileOpening()
    {
        var page = await RenderWithRegionsAsync(Region with { Page = 2 });

        var scrolling =
            page.Instance.Controller.ScrollRegionIntoViewAsync("region", Xunit.TestContext.Current.CancellationToken);
        await Viewer.LoadDocumentAsync(pageCount: 3);
        await scrolling;

        Assert.Equal([new DocumentLoadedArgs(3), 2], page.Instance.Events);
    }

    [Fact]
    public async Task SetToolAsync_ShouldFail_WhenDrawDefaultsHaveBadAppDataKey()
    {
        var page = await OpenAsync();
        var defaults = new PdfDrawDefaults { AppData = new Dictionary<string, string> { ["Section"] = "1" } };

        await Assert.ThrowsAsync<JSException>(() =>
            page.Instance.Controller.SetToolAsync(PdfTool.DrawRectangle, defaults));
    }

    [Fact]
    public async Task ApplyRegions_ShouldKeepUserEdit_WhenBatchIsBasedOnOlderSequence()
    {
        var page = await OpenAsync(regions: Region);
        var moved = new PageRect(90, 70, 150, 80);
        await Viewer.SimulateEditAsync("region", moved, EditGesture.Move);

        // The application hadn't heard of the move, at sequence 3, when it sent this batch.
        await page.InvokeAsync(() => ((IViewerBackend)Viewer.Backend).ApplyRegionsAsync(new RegionBatch([Region], [], 1)));

        Assert.Equal(moved, Assert.Single(Viewer.Regions).Rect);
    }

    [Fact]
    public async Task ApplyRegions_ShouldReplaceUserEdit_WhenBatchIsBasedOnIt()
    {
        var page = await OpenAsync(regions: Region);
        await Viewer.SimulateEditAsync("region", new PageRect(90, 70, 150, 80), EditGesture.Move);

        await page.InvokeAsync(() => ((IViewerBackend)Viewer.Backend).ApplyRegionsAsync(new RegionBatch([Region], [], 3)));

        Assert.Equal(Region.Rect, Assert.Single(Viewer.Regions).Rect);
    }

    [Fact]
    public void SelectedRegionId_ShouldBecomeNull_WhenViewerHasNoSuchRegion()
    {
        var reported = new List<string?>();

        Render<TbPdfViewer>(parameters => parameters
            .Add(viewer => viewer.SelectedRegionId, "missing")
            .Add(viewer => viewer.SelectedRegionIdChanged, (string? id) => reported.Add(id)));

        Assert.Equal([null], reported);
    }

    [Fact]
    public async Task DisposeAsync_ShouldDiscardDraft_WhenItsHandlerIsStillRunning()
    {
        var page = await OpenAsync(parameters => parameters.Add(p => p.ConfirmDraw, true));
        await DrawHeadingsAsync(page);
        var viewer = Viewer;
        _ = viewer.SimulateDrawAsync(new PageRect(10, 20, 100, 40));
        page.WaitForAssertion(() => Assert.Single(viewer.Drafts));

        await DisposeComponentsAsync();

        Assert.True(viewer.IsDisposed);
        Assert.Empty(viewer.Drafts);
    }

    [Fact]
    public async Task MoveRegionByAsync_ShouldReportNudgeAsUserChange_WhenRegionExists()
    {
        var page = await OpenAsync(regions: Region);

        await page.Instance.Controller.MoveRegionByAsync("region", 10, 0);

        var update = Assert.Single(page.Instance.Events.OfType<RegionsChangedArgs>().Single().Updated);
        Assert.Equal((new PageRect(60, 50, 150, 80), EditGesture.Nudge), (update.Region.Rect, update.Gesture));
    }

    [Fact]
    public async Task SettleAsync_ShouldDeliverClearedSelection_WhenApplicationRemovesSelectedRegion()
    {
        var page = await OpenAsync(regions: Region);
        await page.Instance.Controller.SelectRegionAsync("region");
        page.Instance.Regions.Clear();

        await page.InvokeAsync(page.Instance.Refresh);
        await Viewer.SettleAsync();

        Assert.Equal(new SelectionChangedArgs(3, ChangeOrigin.Api, null, 0), page.Instance.Events[^1]);
    }

    [Fact]
    public async Task Commands_ShouldRecordZoom_WhenControllerSetsIt()
    {
        var page = await OpenAsync();

        await page.Instance.Controller.SetZoomAsync(PdfZoomMode.FitPage);

        var command = Assert.Single(Viewer.Commands);
        Assert.Equal(nameof(PdfViewerController.SetZoomAsync), command.Name);
        Assert.Equal([PdfZoomMode.FitPage], command.Arguments);
    }

    [Fact]
    public async Task Commands_ShouldRecordAnnouncement_WhenControllerAnnounces()
    {
        var page = await OpenAsync();

        await page.Instance.Controller.AnnounceAsync("Heading moved back");

        var command = Assert.Single(Viewer.Commands);
        Assert.Equal(nameof(PdfViewerController.AnnounceAsync), command.Name);
        Assert.Equal(["Heading moved back"], command.Arguments);
    }

    /// <summary>Opens a three-page document whose pages have the given text.</summary>
    private async Task<IRenderedComponent<ApplicationPage>> OpenWithTextAsync(params string[] pageText)
    {
        var page = await RenderWithRegionsAsync();
        Viewer.PageText = pageText;
        await Viewer.LoadDocumentAsync(pageCount: 3);
        page.Instance.Events.Clear();
        return page;
    }

    [Fact]
    public async Task SearchAsync_ShouldCountMatchesOnEveryPageAndReportFirst_WhenGivenQuery()
    {
        var page = await OpenWithTextAsync("Total due", "nothing here", "total and TOTAL");

        var result = await page.Instance.Controller.SearchAsync("total",
            cancellationToken: Xunit.TestContext.Current.CancellationToken);

        var expected = new PdfSearchResult("total", 1, 3, 1);
        Assert.Equal(expected, result);
        Assert.Equal(expected, Viewer.SearchResult);
        Assert.Equal(expected, page.Instance.Controller.SearchResult);
        Assert.Equal([expected], page.Instance.Events);
    }

    [Fact]
    public async Task SearchAsync_ShouldCountOnlyMatchingCaseAndTurnToFirstMatch_WhenCaseSensitiveIsOn()
    {
        var page = await OpenWithTextAsync("Total due", "nothing here", "total and TOTAL");

        var result = await page.Instance.Controller.SearchAsync("total", new PdfSearchOptions { CaseSensitive = true },
            Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new PdfSearchResult("total", 1, 1, 3), result);
        Assert.Equal(3, Viewer.CurrentPage);
        Assert.Equal([3, result], page.Instance.Events);
    }

    [Fact]
    public async Task SearchAsync_ShouldSkipPartsOfWords_WhenWholeWordIsOn()
    {
        var page = await OpenWithTextAsync("cat catalog concat", "", "(cat).");

        var result = await page.Instance.Controller.SearchAsync("cat", new PdfSearchOptions { WholeWord = true },
            Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Total);
    }

    [Theory]
    [InlineData("grand\ntotal", "grand total")]
    [InlineData("\uFB01nd it", "find")]
    [InlineData("cafe\u0301 au lait", "caf\u00E9")]
    [InlineData("costs $5.00 (net)", "$5.00 (net)")]
    public async Task SearchAsync_ShouldMatchAsBrowserDoes_WhenGivenTextAndQuery(string text, string query)
    {
        var page = await OpenWithTextAsync(text);

        var result = await page.Instance.Controller.SearchAsync(query,
            cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(1, result.Total);
    }

    [Fact]
    public async Task SearchAsync_ShouldStartAtCurrentPage_WhenEarlierPagesHaveMatches()
    {
        var page = await OpenWithTextAsync("total", "total", "total");
        await Viewer.SimulateScrollToPageAsync(2);

        var result = await page.Instance.Controller.SearchAsync("total",
            cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new PdfSearchResult("total", 2, 3, 2), result);
    }

    [Fact]
    public async Task NextMatchAsync_ShouldWrapToFirstMatch_WhenLastIsCurrent()
    {
        var page = await OpenWithTextAsync("total", "", "total");
        var controller = page.Instance.Controller;
        var token = Xunit.TestContext.Current.CancellationToken;
        await controller.SearchAsync("total", cancellationToken: token);

        var last = await controller.NextMatchAsync(token);
        var first = await controller.NextMatchAsync(token);

        Assert.Equal(new PdfSearchResult("total", 2, 2, 3), last);
        Assert.Equal(new PdfSearchResult("total", 1, 2, 1), first);
        Assert.Equal(1, Viewer.CurrentPage);
    }

    [Fact]
    public async Task PreviousMatchAsync_ShouldWrapToLastMatchAndTurnToItsPage_WhenFirstIsCurrent()
    {
        var page = await OpenWithTextAsync("total", "", "total");
        var controller = page.Instance.Controller;
        await controller.SearchAsync("total", cancellationToken: Xunit.TestContext.Current.CancellationToken);

        var result = await controller.PreviousMatchAsync(Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new PdfSearchResult("total", 2, 2, 3), result);
        Assert.Equal(3, Viewer.CurrentPage);
    }

    [Fact]
    public async Task GoToMatchAsync_ShouldMoveOnlyToAMatchThatExists_WhenGivenAPosition()
    {
        var page = await OpenWithTextAsync("total", "", "total");
        var controller = page.Instance.Controller;
        var token = Xunit.TestContext.Current.CancellationToken;
        await controller.SearchAsync("total", cancellationToken: token);

        var second = await controller.GoToMatchAsync(2, token);
        var beyond = await controller.GoToMatchAsync(3, token);

        Assert.Equal(new PdfSearchResult("total", 2, 2, 3), second);
        Assert.Equal(second, beyond);
        Assert.Equal(3, Viewer.CurrentPage);
    }

    [Fact]
    public async Task GetSearchMatchesAsync_ShouldGiveThoseAskedFor_WhenThereAreMore()
    {
        var page = await OpenWithTextAsync("Sub total\n and total", "", "total");
        var controller = page.Instance.Controller;
        var token = Xunit.TestContext.Current.CancellationToken;
        var before = await controller.GetSearchMatchesAsync(1, 5, token);
        await controller.SearchAsync("total", cancellationToken: token);

        var matches = await controller.GetSearchMatchesAsync(2, 5, token);
        var first = await controller.GetSearchMatchesAsync(1, 1, token);

        Assert.Empty(before);
        Assert.Equal([new(2, 1, "Sub total and ", "total", ""), new(3, 3, "", "total", "")], matches);
        Assert.Equal([new PdfSearchMatch(1, 1, "Sub ", "total", " and total")], first);
    }

    [Fact]
    public async Task NextMatchAsync_ShouldReturnEmptyResultAndReportNothing_WhenThereIsNoSearch()
    {
        var page = await OpenWithTextAsync("total");

        var result = await page.Instance.Controller.NextMatchAsync(Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new PdfSearchResult("", 0, 0, null), result);
        Assert.Empty(page.Instance.Events);
    }

    [Fact]
    public async Task ClearSearchAsync_ShouldReportEndedSearch_WhenThereIsOne()
    {
        var page = await OpenWithTextAsync("total");
        var controller = page.Instance.Controller;
        await controller.SearchAsync("total", cancellationToken: Xunit.TestContext.Current.CancellationToken);

        await controller.ClearSearchAsync();

        Assert.Null(Viewer.SearchResult);
        Assert.Null(controller.SearchResult);
        Assert.Equal(new PdfSearchResult("", 0, 0, null), page.Instance.Events[^1]);
    }

    [Fact]
    public async Task SearchAsync_ShouldEndSearch_WhenGivenOnlyWhitespace()
    {
        var page = await OpenWithTextAsync("total");
        var controller = page.Instance.Controller;
        await controller.SearchAsync("total", cancellationToken: Xunit.TestContext.Current.CancellationToken);

        var result = await controller.SearchAsync("  ", cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(new PdfSearchResult("", 0, 0, null), result);
        Assert.Null(Viewer.SearchResult);
    }

    [Fact]
    public async Task SearchAsync_ShouldWaitForDocument_WhenIssuedWhileOpening()
    {
        var page = await RenderWithRegionsAsync();
        Viewer.PageText = ["total"];

        var searching = page.Instance.Controller.SearchAsync("total",
            cancellationToken: Xunit.TestContext.Current.CancellationToken);
        var answeredBeforeLoad = searching.IsCompleted;
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.False(answeredBeforeLoad);
        Assert.Equal(new PdfSearchResult("total", 1, 1, 1), await searching);
    }

    [Fact]
    public async Task SearchAsync_ShouldFail_WhenNoDocumentIsOpen()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await Assert.ThrowsAsync<JSException>(() =>
            controller.SearchAsync("total", cancellationToken: Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Search_ShouldEnd_WhenAnotherDocumentOpens()
    {
        var controller = new PdfViewerController();
        var results = new List<PdfSearchResult>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, controller)
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.OnSearchChanged, results.Add));
        Viewer.PageText = ["total"];
        await Viewer.LoadDocumentAsync();
        await controller.SearchAsync("total", cancellationToken: Xunit.TestContext.Current.CancellationToken);

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await Viewer.SettleAsync();

        Assert.Null(Viewer.SearchResult);
        Assert.Null(controller.SearchResult);
        Assert.Equal(new PdfSearchResult("", 0, 0, null), results[^1]);
    }

    [Fact]
    public async Task Commands_ShouldRecordSearch_WhenControllerSearches()
    {
        var page = await OpenWithTextAsync("total");
        var options = new PdfSearchOptions { WholeWord = true };

        await page.Instance.Controller.SearchAsync("total", options, Xunit.TestContext.Current.CancellationToken);

        var command = Assert.Single(Viewer.Commands);
        Assert.Equal(nameof(PdfViewerController.SearchAsync), command.Name);
        Assert.Equal(["total", options], command.Arguments);
    }

    /// <summary>A page that binds its selection to its viewer's and records every value the binding writes.</summary>
    private sealed class BindingPage : ComponentBase
    {
        public List<PdfRegion> Regions { get; } =
            [new("a", 1, new PageRect(10, 10, 50, 50)), new("b", 1, new PageRect(100, 10, 50, 50))];

        public string? SelectedId { get; private set; }

        public List<string?> Writes { get; } = [];

        public PdfViewerController Controller { get; } = new();

        public void Select(string? id)
        {
            SelectedId = id;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbPdfViewer>(0);
            builder.AddComponentParameter(1, nameof(TbPdfViewer.Source), (PdfSource?)"/a.pdf");
            builder.AddComponentParameter(2, nameof(TbPdfViewer.Regions), Regions);
            builder.AddComponentParameter(3, nameof(TbPdfViewer.SelectedRegionId), SelectedId);
            builder.AddComponentParameter(4, nameof(TbPdfViewer.SelectedRegionIdChanged),
                EventCallback.Factory.Create<string?>(this, id =>
                {
                    Writes.Add(id);
                    SelectedId = id;
                }));
            builder.AddComponentParameter(5, nameof(TbPdfViewer.Controller), Controller);
            builder.CloseComponent();
        }
    }

    /// <summary>Selects a region from the page, and waits for the viewer to have it selected.</summary>
    private async Task SelectFromPageAsync(IRenderedComponent<BindingPage> page, string? id)
    {
        await page.InvokeAsync(() => page.Instance.Select(id));
        page.WaitForAssertion(() => Assert.Equal(id is null ? [] : [id], Viewer.SelectedRegionIds));
    }

    [Fact]
    public async Task SelectedRegionIdChanged_ShouldEchoTheValue_WhenThePageSelectsARegion()
    {
        var page = Render<BindingPage>();
        await Viewer.LoadDocumentAsync();

        await SelectFromPageAsync(page, "b");

        page.WaitForAssertion(() => Assert.Equal(["b"], page.Instance.Writes));
    }

    [Fact]
    public async Task SelectedRegionId_ShouldStayAtTheNewerValue_WhenAReplacedSelectionIsReportedLate()
    {
        var page = Render<BindingPage>();
        await Viewer.LoadDocumentAsync();
        Viewer.HoldChangeReports();

        await SelectFromPageAsync(page, "b");
        await SelectFromPageAsync(page, null);
        await Viewer.ReleaseChangeReportsAsync();

        Assert.Null(page.Instance.SelectedId);
        Assert.DoesNotContain("b", page.Instance.Writes);
        Assert.Empty(Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SelectedRegionId_ShouldFollowTheUser_WhenTheUserSelectsWhileAReplacedSelectionIsReportedLate()
    {
        var page = Render<BindingPage>();
        await Viewer.LoadDocumentAsync();
        Viewer.HoldChangeReports();

        await SelectFromPageAsync(page, "b");
        await SelectFromPageAsync(page, null);
        await Viewer.SimulateClickAsync("a");
        await Viewer.ReleaseChangeReportsAsync();

        Assert.Equal("a", page.Instance.SelectedId);
        Assert.DoesNotContain("b", page.Instance.Writes);
        Assert.Equal(["a"], Viewer.SelectedRegionIds);
    }

    [Fact]
    public async Task SelectedRegionId_ShouldFollowTheController_WhenNothingNewerReplacedItsSelection()
    {
        var page = Render<BindingPage>();
        await Viewer.LoadDocumentAsync();
        Viewer.HoldChangeReports();

        await page.Instance.Controller.SelectRegionAsync("b");
        await Viewer.ReleaseChangeReportsAsync();

        Assert.Equal("b", page.Instance.SelectedId);
    }

    /// <summary>Compares the lists inside, which records compare by reference.</summary>
    private sealed class RegionsChangedComparer : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) =>
            x is RegionsChangedArgs first && y is RegionsChangedArgs second && first.Sequence == second.Sequence &&
            first.Added.SequenceEqual(second.Added) && first.Updated.SequenceEqual(second.Updated) &&
            first.Removed.SequenceEqual(second.Removed);

        public int GetHashCode(object obj) => 0;
    }
}
