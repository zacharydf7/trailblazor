using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public sealed class TbPdfViewerPageColorsTests : BunitContext
{
    public TbPdfViewerPageColorsTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
    }

    private FakePdfViewer Viewer { get; }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null)
    {
        var viewer = Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(component => component.Source, "/guide.pdf");
            more?.Invoke(parameters);
        });
        await Viewer.LoadDocumentAsync(pageCount: 3);
        return viewer;
    }

    private static IElement? Button(IRenderedComponent<TbPdfViewer> viewer, string name = "Dark pages") =>
        viewer.FindAll("button").SingleOrDefault(button => button.GetAttribute("aria-label") == name);

    private static bool IsPressed(IRenderedComponent<TbPdfViewer> viewer) =>
        Button(viewer)!.GetAttribute("aria-pressed") == "true";

    [Fact]
    public async Task Pages_ShouldKeepTheirOwnColors_WhenPageColorsIsNotSet()
    {
        var viewer = await OpenAsync();

        await Viewer.SetDarkThemeAsync(true);

        Assert.False(Viewer.PagesAreDark);
        Assert.False(IsPressed(viewer));
    }

    [Fact]
    public async Task DarkPagesButton_ShouldSwitchTheColorsAndReportEach_WhenClickedTwice()
    {
        var reported = new List<PdfPageColors>();
        var viewer = await OpenAsync(parameters =>
            parameters.Add(component => component.PageColorsChanged, (PdfPageColors colors) => reported.Add(colors)));

        await Button(viewer)!.ClickAsync(new MouseEventArgs());
        var darkAfterFirst = (Viewer.PagesAreDark, IsPressed(viewer));
        await Button(viewer)!.ClickAsync(new MouseEventArgs());

        Assert.Equal((true, true), darkAfterFirst);
        Assert.False(Viewer.PagesAreDark);
        Assert.False(IsPressed(viewer));
        Assert.Equal([PdfPageColors.Dark, PdfPageColors.Original], reported);
    }

    [Fact]
    public async Task DarkPagesButton_ShouldFollowTheTheme_WhenPageColorsIsTheme()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.PageColors, PdfPageColors.Theme));
        var pressedInLight = IsPressed(viewer);

        await Viewer.SetDarkThemeAsync(true);
        var pressedInDark = IsPressed(viewer);
        await Button(viewer)!.ClickAsync(new MouseEventArgs());

        Assert.False(pressedInLight);
        Assert.True(pressedInDark);
        Assert.Equal(PdfPageColors.Original, Viewer.PageColors);
        Assert.False(Viewer.PagesAreDark);
    }

    [Fact]
    public async Task PageColors_ShouldKeepTheUsersChoiceUntilANewValue_WhenTheParentRendersAgain()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.PageColors, PdfPageColors.Theme));
        await Button(viewer)!.ClickAsync(new MouseEventArgs());

        viewer.Render(parameters => parameters.Add(component => component.PageColors, PdfPageColors.Theme));
        var afterSameValue = Viewer.PageColors;
        viewer.Render(parameters => parameters.Add(component => component.PageColors, PdfPageColors.Original));

        Assert.Equal(PdfPageColors.Dark, afterSameValue);
        Assert.Equal(PdfPageColors.Original, Viewer.PageColors);
    }

    [Fact]
    public async Task Toolbar_ShouldLeaveOutDarkPages_WhenShowPageColorsIsOff()
    {
        var viewer = await OpenAsync(parameters => parameters
            .Add(component => component.ShowPageColors, false).Add(component => component.PageColors, PdfPageColors.Dark));

        Assert.Null(Button(viewer));
        Assert.True(Viewer.PagesAreDark);
    }

    [Fact]
    public async Task DarkPagesButton_ShouldTakeItsName_WhenGivenALabel()
    {
        var viewer = await OpenAsync(parameters =>
            parameters.Add(component => component.Labels, new PdfViewerLabels { DarkPages = "Night reading" }));

        Assert.NotNull(Button(viewer, "Night reading"));
    }

    [Fact]
    public async Task Thumbnails_ShouldMatchThePagesWhileTheAppsOwnKeepTheDocumentsColors_WhenThePagesTurnDark()
    {
        var controller = new PdfViewerController();
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SidePanelOpen, true)
            .Add(component => component.Controller, controller));
        string? Thumbnail() => viewer.Find("[data-part=thumbnail][data-page-number='1'] img").GetAttribute("src");
        viewer.WaitForAssertion(() => Assert.Equal("fake-thumbnail:1:120", Thumbnail()));

        await Button(viewer)!.ClickAsync(new MouseEventArgs());

        viewer.WaitForAssertion(() => Assert.Equal("fake-thumbnail:1:120:dark", Thumbnail()));
        var own = await controller.GetThumbnailUrlAsync(1, 120, Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("fake-thumbnail:1:120", own);
    }

    [Fact]
    public async Task RegionStyle_ShouldReachTheViewer_WhenSetAndChanged()
    {
        var amber = new PdfRegionStyle { Color = "light-dark(#b45309, #fbbf24)" };
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.RegionStyle, amber));
        var first = Viewer.RegionStyle;

        viewer.Render(parameters => parameters.Add(component => component.RegionStyle, null));

        Assert.Equal(amber, first);
        Assert.Null(Viewer.RegionStyle);
    }
}
