using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>The side panel's Layers tab and the controller's layers.</summary>
public sealed class TbPdfViewerLayersTests : BunitContext
{
    private static readonly PdfLayer[] TrailMap =
    [
        new("contours", "Contours", true, []),
        new(null, "Names", true, [new("english", "English", true, []), new("spanish", "Spanish", false, [])]),
        new(null, null, false, [new("draft", "Draft", false, [])]),
    ];

    private readonly PdfViewerController _controller = new();

    public TbPdfViewerLayersTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
        Viewer.Layers = TrailMap;
    }

    private FakePdfViewer Viewer { get; }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null)
    {
        var viewer = Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(component => component.Source, "/map.pdf")
                .Add(component => component.Controller, _controller)
                .Add(component => component.SidePanelOpen, true);
            more?.Invoke(parameters);
        });
        await Viewer.LoadDocumentAsync(pageCount: 2);
        return viewer;
    }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenLayersAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null)
    {
        var viewer = await OpenAsync(more);
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Layers");
        return viewer;
    }

    private static IEnumerable<string> Rows(IRenderedComponent<TbPdfViewer> viewer)
    {
        var tree = viewer.Tb().Tree("Layers");
        return tree.Texts.Select(text => $"{text}: {tree.Row(text).GetAttribute("aria-checked")}");
    }

    private static Task ResetAsync(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("button").Single(button => button.TextContent.Trim() == "Reset layers")
            .ClickAsync(new MouseEventArgs());

    private IEnumerable<FakePdfCommand> Commands(string name) => Viewer.Commands.Where(each => each.Name == name);

    [Fact]
    public async Task LayersTab_ShouldListTheLayersUnderTheirHeadings_WhenTheDocumentHasSome()
    {
        var viewer = await OpenLayersAsync();

        Assert.Equal(["Pages", "Outline", "Layers"], viewer.Tb().Tabs("Pages and outline").Tabs);
        Assert.Equal(["Contours: true", "Names: true", "English: true", "Spanish: false", "Other layers: false",
            "Draft: false"], Rows(viewer));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task LayersTab_ShouldBeLeftOut_WhenTheDocumentHasNoneOrTheyAreOff(bool shown, bool some)
    {
        Viewer.Layers = some ? TrailMap : [];

        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowLayers, shown));

        Assert.Equal(["Pages", "Outline"], viewer.Tb().Tabs("Pages and outline").Tabs);
        Assert.Equal(shown ? 1 : 0, Commands(nameof(PdfViewerController.GetLayersAsync)).Count());
    }

    [Fact]
    public async Task Layer_ShouldShowAndHide_WhenItsBoxIsPressed()
    {
        var viewer = await OpenLayersAsync();
        var tree = viewer.Tb().Tree("Layers");

        await tree.CheckAsync("Names", "Spanish");
        await tree.UncheckAsync("Contours");

        Assert.Equal(["Contours: false", "Names: true", "English: true", "Spanish: true", "Other layers: false",
            "Draft: false"], Rows(viewer));
        Assert.Equal([("spanish", true), ("contours", false)],
            Commands(nameof(PdfViewerController.SetLayersVisibleAsync)).Select(command =>
                (Assert.Single((IReadOnlyList<string>)command.Arguments[0]!), (bool)command.Arguments[1]!)));
    }

    [Fact]
    public async Task Heading_ShouldHideAndShowEveryLayerUnderItAtOnce_WhenItsBoxIsPressed()
    {
        var viewer = await OpenLayersAsync();
        var tree = viewer.Tb().Tree("Layers");

        await tree.UncheckAsync("Names");
        await tree.CheckAsync("Names");

        var commands = Commands(nameof(PdfViewerController.SetLayersVisibleAsync)).ToList();
        Assert.Equal([false, true], commands.Select(command => command.Arguments[1]));
        // Spanish comes first because the last one shown is the one that stays where they exclude each other.
        Assert.All(commands, command => Assert.Equal(["spanish", "english"],
            (IReadOnlyList<string>)command.Arguments[0]!));
        Assert.Equal(["Names: true", "English: true", "Spanish: true"], Rows(viewer).Skip(1).Take(3));
    }

    [Fact]
    public async Task Layers_ShouldShowWhatTheBrowserSays_WhenShowingOneHidesAnother()
    {
        var viewer = await OpenLayersAsync();
        // What a browser answers once Spanish shows, in a document that shows only one of the two at a time.
        Viewer.Layers = [TrailMap[0], new(null, "Names", false, [new("english", "English", false, []),
            new("spanish", "Spanish", false, [])])];

        await viewer.Tb().Tree("Layers").CheckAsync("Names", "Spanish");

        Assert.Equal(["Contours: true", "Names: true", "English: false", "Spanish: true"], Rows(viewer));
    }

    [Fact]
    public async Task ResetButton_ShouldShowTheLayersAsTheDocumentHasThemAndSaySo_WhenPressed()
    {
        var viewer = await OpenLayersAsync();
        var atFirst = Rows(viewer).ToList();
        await viewer.Tb().Tree("Layers").UncheckAsync("Names");
        var changed = Rows(viewer).ToList();

        await ResetAsync(viewer);

        Assert.NotEqual(atFirst, changed);
        Assert.Equal(atFirst, Rows(viewer));
        Assert.Equal("Layers reset", Assert.Single(Commands(nameof(PdfViewerController.AnnounceAsync))).Arguments[0]);
    }

    [Fact]
    public async Task Viewer_ShouldFollowTheApp_WhenItsCodeHidesALayer()
    {
        var (changes, recolorings) = (0, 0);
        var viewer = await OpenLayersAsync(parameters =>
            parameters.Add(component => component.OnLayersChanged, () => changes++));
        _controller.PagesRecolored += () => recolorings++;

        await _controller.SetLayersVisibleAsync(["contours"], false);
        await _controller.SetLayersVisibleAsync(["contours"], false);

        Assert.Equal((1, 1), (changes, recolorings));
        Assert.Contains("Contours: false", Rows(viewer));
        Assert.False((await _controller.GetLayersAsync(Xunit.TestContext.Current.CancellationToken))[0].Visible);
    }

    [Fact]
    public async Task Thumbnails_ShouldBeDrawnAgain_WhenLayersChange()
    {
        await OpenAsync();
        var before = Commands(nameof(PdfViewerController.GetShownThumbnailUrlAsync)).Count();

        await _controller.SetLayersVisibleAsync(["contours"], false);

        Assert.NotEqual(0, before);
        Assert.Equal(before * 2, Commands(nameof(PdfViewerController.GetShownThumbnailUrlAsync)).Count());
    }

    [Fact]
    public async Task SetLayersVisibleAsync_ShouldReportAnErrorAndChangeNone_WhenNoLayerHasTheId()
    {
        var errors = new List<PdfError>();
        var changes = 0;
        await OpenAsync(parameters => parameters.Add(component => component.OnError, errors.Add)
            .Add(component => component.OnLayersChanged, () => changes++));

        await _controller.SetLayersVisibleAsync(["contours", "rivers"], false);

        Assert.Equal(new PdfError(PdfErrorCode.Command, "The document has no layer \"rivers\".", DocumentClosed: false),
            Assert.Single(errors));
        Assert.Equal(0, changes);
        Assert.True(Viewer.Layers[0].Visible);
    }

    [Fact]
    public async Task Layers_ShouldBeTheNextDocumentsOwn_WhenAnotherOneOpens()
    {
        var viewer = await OpenLayersAsync();
        await viewer.Tb().Tree("Layers").UncheckAsync("Contours");

        viewer.Render(parameters => parameters.Add(component => component.Source, "/other-map.pdf"));
        await Viewer.LoadDocumentAsync(pageCount: 2);

        Assert.Equal("Contours: true", Rows(viewer).First());
    }

    [Fact]
    public async Task GetLayersAsync_ShouldFail_WhenTheDocumentHasClosed()
    {
        var viewer = await OpenAsync();
        viewer.Render(parameters => parameters.Add(component => component.Source, null));

        await Assert.ThrowsAsync<JSException>(() =>
            _controller.GetLayersAsync(Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LayersTab_ShouldUseTheLabels_WhenGivenSome()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.Labels, new PdfViewerLabels
        {
            Layers = "Map layers", OtherLayers = "More", ResetLayers = "Start over", LayersReset = "Started over",
        }));
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Map layers");

        await viewer.FindAll("button").Single(button => button.TextContent.Trim() == "Start over")
            .ClickAsync(new MouseEventArgs());

        Assert.Contains("More", viewer.Tb().Tree("Map layers").Texts);
        Assert.Equal("Started over", Assert.Single(Commands(nameof(PdfViewerController.AnnounceAsync))).Arguments[0]);
    }
}
