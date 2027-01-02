using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public sealed class TbPdfViewerSidePanelTests : BunitContext
{
    private static readonly PdfOutlineItem[] Outline =
    [
        new("Chapter 1", 1, [new("Section 1.1", 2, [])]),
        new("Chapter 2", 3, []),
        new("Trail map", null, []),
    ];

    public TbPdfViewerSidePanelTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private IRenderedComponent<TbPdfViewer> RenderViewer(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null) =>
        Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(viewer => viewer.Source, "/guide.pdf");
            more?.Invoke(parameters);
        });

    private IEnumerable<FakePdfCommand> ThumbnailsDrawn(int page) => Viewer.Commands.Where(command =>
        command.Name == nameof(PdfViewerController.GetShownThumbnailUrlAsync) && Equals(command.Arguments[0], page));

    // Found by its pressed state, since a test can rename it through the labels.
    private static IElement ToggleButton(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.Find(".tb-pdf-toolbar button[aria-pressed]");

    private async Task<IRenderedComponent<TbPdfViewer>> OpenPanelAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null,
        IReadOnlyList<PdfOutlineItem>? outline = null)
    {
        var viewer = RenderViewer(more);
        Viewer.Outline = outline ?? [];
        await Viewer.LoadDocumentAsync(pageCount: 3);
        await ToggleButton(viewer).ClickAsync(new MouseEventArgs());
        return viewer;
    }

    [Fact]
    public void ToggleButton_ShouldWaitForADocument_WhenNoneIsOpen()
    {
        var viewer = RenderViewer();

        Assert.True(ToggleButton(viewer).HasAttribute("disabled"));
        Assert.Empty(viewer.FindAll("[data-part=side-panel]"));
    }

    [Fact]
    public async Task ToggleButton_ShouldOpenThePanelAndSaySo_WhenClicked()
    {
        bool? reported = null;
        var viewer = await OpenPanelAsync(parameters =>
            parameters.Add(component => component.SidePanelOpenChanged, (bool open) => reported = open));

        Assert.Equal("true", ToggleButton(viewer).GetAttribute("aria-pressed"));
        Assert.Single(viewer.FindAll("aside[data-part=side-panel][aria-label='Pages and outline']"));
        Assert.Equal(["Pages", "Outline"], viewer.Tb().Tabs("Pages and outline").Tabs);
        Assert.True(reported);
    }

    [Fact]
    public async Task ToggleButton_ShouldCloseThePanel_WhenClickedAgain()
    {
        var viewer = await OpenPanelAsync();

        await ToggleButton(viewer).ClickAsync(new MouseEventArgs());

        Assert.Equal("false", ToggleButton(viewer).GetAttribute("aria-pressed"));
        Assert.Empty(viewer.FindAll("[data-part=side-panel]"));
    }

    [Fact]
    public async Task Thumbnails_ShouldNameEachPageAndMarkTheCurrentOne_WhenThePanelOpens()
    {
        var viewer = await OpenPanelAsync();

        var first = viewer.Find("[data-part=thumbnail][data-page-number='1']");
        Assert.Equal("Page 1 of 3", first.GetAttribute("aria-label"));
        Assert.Equal("page", first.GetAttribute("aria-current"));
        viewer.WaitForAssertion(() =>
            Assert.Equal("fake-thumbnail:1:120", viewer.Find("[data-page-number='1'] img").GetAttribute("src")));
        Assert.Null(viewer.Find("[data-page-number='2']").GetAttribute("aria-current"));
    }

    [Fact]
    public async Task Thumbnail_ShouldBeDrawnAgain_WhenTheAppSetsOrClearsItsPagesRotation()
    {
        var controller = new PdfViewerController();
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, controller));
        viewer.WaitForAssertion(() => Assert.Single(ThumbnailsDrawn(1)));

        await viewer.InvokeAsync(() => controller.SetPageRotationAsync(1, PageRotation.Clockwise90));
        viewer.WaitForAssertion(() => Assert.Equal(2, ThumbnailsDrawn(1).Count()));
        await viewer.InvokeAsync(() => controller.SetPageRotationAsync(1, null));

        viewer.WaitForAssertion(() => Assert.Equal(3, ThumbnailsDrawn(1).Count()));
        Assert.Single(ThumbnailsDrawn(2));
    }

    [Fact]
    public async Task Thumbnail_ShouldBeDrawnAgainAndTheAppTold_WhenTheScreensPixelRatioChanges()
    {
        var controller = new PdfViewerController();
        var recolored = 0;
        controller.PagesRecolored += () => recolored++;
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, controller));
        viewer.WaitForAssertion(() => Assert.Single(ThumbnailsDrawn(1)));

        await viewer.InvokeAsync(viewer.Instance.HandlePixelRatioChanged);

        viewer.WaitForAssertion(() => Assert.Equal(2, ThumbnailsDrawn(1).Count()));
        Assert.Equal(1, recolored);
    }

    [Fact]
    public async Task PageRotations_ShouldBeForgotten_WhenAnotherDocumentOpens()
    {
        var controller = new PdfViewerController();
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, controller));
        await viewer.InvokeAsync(() => controller.SetPageRotationAsync(1, PageRotation.Clockwise90));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/map.pdf"));

        Assert.Null(controller.PageRotationOf(1));
    }

    [Fact]
    public void Thumbnail_ShouldShowTheLatestImage_WhenAnEarlierOneFinishesLast()
    {
        var loads = new Queue<TaskCompletionSource<string?>>();
        var thumbnail = Render<PdfViewerThumbnail>(parameters => parameters
            .Add(component => component.Page, 1).Add(component => component.Name, "Page 1 of 3")
            .Add(component => component.Load, (int _) => Enqueue(loads).Task));
        loads.Dequeue().SetResult("upright");

        thumbnail.Render(parameters => parameters.Add(component => component.Rotation, PageRotation.Clockwise90));
        thumbnail.Render(parameters => parameters.Add(component => component.Rotation, (PageRotation?)null));
        var (turned, upright) = (loads.Dequeue(), loads.Dequeue());
        thumbnail.InvokeAsync(() => upright.SetResult("upright again"));
        thumbnail.InvokeAsync(() => turned.SetResult("turned"));

        Assert.Equal("upright again", thumbnail.Find("img").GetAttribute("src"));
    }

    private static TaskCompletionSource<string?> Enqueue(Queue<TaskCompletionSource<string?>> loads)
    {
        var load = new TaskCompletionSource<string?>();
        loads.Enqueue(load);
        return load;
    }

    [Fact]
    public async Task PageRotations_ShouldBeKept_WhenTheAppSwapsControllers()
    {
        var first = new PdfViewerController();
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, first));
        await viewer.InvokeAsync(() => first.SetPageRotationAsync(1, PageRotation.Clockwise90));
        var second = new PdfViewerController();

        viewer.Render(parameters => parameters.Add(component => component.Controller, second));

        viewer.WaitForAssertion(() => Assert.Equal(PageRotation.Clockwise90, second.PageRotationOf(1)));
    }

    [Fact]
    public async Task PageRotations_ShouldBeForgotten_WhenSetBeforeADocumentOpens()
    {
        var controller = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));
        await viewer.InvokeAsync(() => controller.SetPageRotationAsync(1, PageRotation.Clockwise90));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/guide.pdf"));

        Assert.Null(controller.PageRotationOf(1));
    }

    [Fact]
    public async Task Thumbnail_ShouldGoToItsPage_WhenChosen()
    {
        var controller = new PdfViewerController();
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, controller));

        await viewer.Find("[data-part=thumbnail][data-page-number='3']").ClickAsync(new MouseEventArgs());

        Assert.Equal(3, controller.CurrentPage);
        Assert.Equal("page", viewer.Find("[data-page-number='3']").GetAttribute("aria-current"));
    }

    [Fact]
    public async Task OutlineEntry_ShouldGoToItsPage_WhenChosen()
    {
        var controller = new PdfViewerController();
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, controller),
            Outline);
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        await viewer.Tb().Tree("Outline").ExpandAsync("Chapter 1");
        await viewer.Tb().Tree("Outline").SelectAsync("Chapter 1", "Section 1.1");

        Assert.Equal(["Chapter 1", "Section 1.1", "Chapter 2", "Trail map"], viewer.Tb().Tree("Outline").Texts);
        Assert.Equal(2, controller.CurrentPage);
    }

    [Fact]
    public async Task Outline_ShouldCarryNoContextKeys_WhenShown()
    {
        var viewer = await OpenPanelAsync(_ => { }, Outline);

        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        Assert.NotEmpty(viewer.FindAll("[role=treeitem]"));
        Assert.Empty(viewer.FindAll("[data-context-key]"));
    }

    [Fact]
    public async Task OutlineEntry_ShouldGoToItsPageAgain_WhenChosenAgainAfterThePageMoved()
    {
        var controller = new PdfViewerController();
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Controller, controller),
            Outline);
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");
        await viewer.Tb().Tree("Outline").SelectAsync("Chapter 2");
        await controller.GoToPageAsync(1, Xunit.TestContext.Current.CancellationToken);

        await viewer.Tb().Tree("Outline").SelectAsync("Chapter 2");

        Assert.Equal(3, controller.CurrentPage);
    }

    [Fact]
    public async Task Panel_ShouldReadTheOutline_WhenOpenedFromCodeAfterTheDocumentLoads()
    {
        var viewer = RenderViewer();
        Viewer.Outline = Outline;
        await Viewer.LoadDocumentAsync(pageCount: 3);

        viewer.Render(parameters => parameters.Add(component => component.SidePanelOpen, true));
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        viewer.WaitForAssertion(() => Assert.Contains("Chapter 2", viewer.Tb().Tree("Outline").Texts));
    }

    [Fact]
    public async Task Panel_ShouldOpenOnTheTabItLastShowed_WhenClosedAndOpenedAgain()
    {
        var viewer = await OpenPanelAsync();
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        viewer.Render(parameters => parameters.Add(component => component.SidePanelOpen, false));
        viewer.Render(parameters => parameters.Add(component => component.SidePanelOpen, true));

        Assert.Equal("Outline", viewer.Tb().Tabs("Pages and outline").Selected);
    }

    [Fact]
    public async Task Outline_ShouldSaySo_WhenTheDocumentHasNone()
    {
        var viewer = await OpenPanelAsync();

        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        Assert.Contains("This document has no outline.", viewer.Find("[data-part=side-panel]").TextContent);
    }

    [Fact]
    public async Task Panel_ShouldShowWithTheDocument_WhenOpenFromTheStart()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.SidePanelOpen, true));
        Viewer.Outline = Outline;

        await Viewer.LoadDocumentAsync(pageCount: 3);
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        Assert.Contains("Chapter 2", viewer.Tb().Tree("Outline").Texts);
    }

    [Fact]
    public async Task ToggleButton_ShouldNotShow_WhenShowSidePanelIsOff()
    {
        var viewer = RenderViewer(parameters => parameters.Add(component => component.ShowSidePanel, false)
            .Add(component => component.SidePanelOpen, true));
        await Viewer.LoadDocumentAsync(pageCount: 3);

        Assert.Empty(viewer.FindAll("button[aria-label='Pages and outline']"));
        Assert.Empty(viewer.FindAll("[data-part=side-panel]"));
    }

    [Fact]
    public async Task Panel_ShouldUseTheLabels_WhenGivenSome()
    {
        var labels = new PdfViewerLabels
        {
            SidePanel = "Seiten und Gliederung", Pages = "Seiten", Outline = "Gliederung",
            NoOutline = "Keine Gliederung.",
        };
        var viewer = await OpenPanelAsync(parameters => parameters.Add(component => component.Labels, labels));

        Assert.Equal(["Seiten", "Gliederung"], viewer.Tb().Tabs("Seiten und Gliederung").Tabs);
        await viewer.Tb().Tabs("Seiten und Gliederung").SelectAsync("Gliederung");
        Assert.Contains("Keine Gliederung.", viewer.Find("[data-part=side-panel]").TextContent);
    }
}
