using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>The side panel's list of a search's matches, and the find bar's button that opens it.</summary>
public sealed class TbPdfViewerSearchResultsTests : BunitContext
{
    private readonly PdfViewerController _controller = new();

    public TbPdfViewerSearchResultsTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
        Viewer.PageText = ["Ridge loop", "The ridge and the\nRidge hut", "Valley"];
    }

    private FakePdfViewer Viewer { get; }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null)
    {
        var viewer = Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(component => component.Source, "/a.pdf").Add(component => component.Controller, _controller)
                .Add(component => component.SearchOpen, true);
            more?.Invoke(parameters);
        });
        await Viewer.LoadDocumentAsync(pageCount: 3);
        return viewer;
    }

    private static Task SearchAsync(IRenderedComponent<TbPdfViewer> viewer, string text) =>
        viewer.Tb().TextField("Find in document").EnterAsync(text);

    private static IElement? ResultsButton(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("[data-part=search] button").SingleOrDefault(button => button.GetAttribute("aria-label") == "Results");

    private static Task PressResultsAsync(IRenderedComponent<TbPdfViewer> viewer) =>
        ResultsButton(viewer)!.ClickAsync(new MouseEventArgs());

    private static TbTabsDriver Tabs(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.Tb().Tabs("Pages and outline");

    private static IEnumerable<string> Matches(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("[data-part=search-match]").Select(match => string.Concat(match.Children[0].TextContent, ": ",
            match.Children[1].InnerHtml));

    private static IElement? Current(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("[data-part=search-match][aria-current=true]").SingleOrDefault();

    [Fact]
    public async Task ResultsButton_ShouldListEachMatchWithThePageAndTextAroundIt_WhenPressed()
    {
        List<bool> told = [];
        var viewer = await OpenAsync(parameters =>
            parameters.Add(component => component.SidePanelOpenChanged, told.Add));
        Assert.True(ResultsButton(viewer)!.HasAttribute("disabled"));
        await SearchAsync(viewer, "ridge");

        await PressResultsAsync(viewer);

        Assert.Equal(["Pages", "Outline", "Results"], Tabs(viewer).Tabs);
        Assert.Equal("Results", Tabs(viewer).Selected);
        viewer.WaitForAssertion(() => Assert.Equal(["Page 1 of 3: <mark>Ridge</mark> loop",
            "Page 2 of 3: The <mark>ridge</mark> and the Ridge hut",
            "Page 2 of 3: The ridge and the <mark>Ridge</mark> hut"], Matches(viewer)));
        Assert.Equal("true", ResultsButton(viewer)!.GetAttribute("aria-pressed"));

        await PressResultsAsync(viewer);

        Assert.Empty(viewer.FindAll("[data-part=side-panel]"));
        Assert.Equal("false", ResultsButton(viewer)!.GetAttribute("aria-pressed"));
        Assert.Equal([true, false], told);
    }

    [Fact]
    public async Task Match_ShouldBecomeTheCurrentOne_WhenChosenOrSteppedTo()
    {
        var viewer = await OpenAsync();
        await SearchAsync(viewer, "ridge");
        await PressResultsAsync(viewer);
        viewer.WaitForAssertion(() => Assert.Contains("loop", Current(viewer)!.TextContent));

        await viewer.Tb().VirtualList("Results").Item(2).QuerySelector("button")!.ClickAsync(new MouseEventArgs());

        Assert.Equal(new PdfSearchResult("ridge", 3, 3, 2), _controller.SearchResult);
        Assert.Contains("Ridge hut", Current(viewer)!.TextContent);

        await viewer.InvokeAsync(() => _controller.PreviousMatchAsync());

        Assert.Equal(2, _controller.SearchResult!.Index);
        Assert.Contains("ridge and", Current(viewer)!.TextContent);
        Assert.Equal([2, 1], JSInterop.Invocations["scrollToIndex"].Select(call => call.Arguments[0]));
    }

    [Fact]
    public async Task Results_ShouldListTheNewMatches_WhenAnotherSearchFindsAsMany()
    {
        Viewer.PageText = ["Pine. pine", "", ""];
        var viewer = await OpenAsync();
        await viewer.InvokeAsync(() => _controller.SearchAsync("pine", new() { CaseSensitive = true }));
        // The bar's own button is off while the bar has no search of its own.
        viewer.Render(parameters => parameters.Add(component => component.SidePanelOpen, true));
        await Tabs(viewer).SelectAsync("Results");
        viewer.WaitForAssertion(() => Assert.Equal(["Page 1 of 3: Pine. <mark>pine</mark>"], Matches(viewer)));
        Viewer.PageText = ["Pine", "", ""];

        await viewer.InvokeAsync(() => _controller.SearchAsync("pine"));

        viewer.WaitForAssertion(() => Assert.Equal(["Page 1 of 3: <mark>Pine</mark>"], Matches(viewer)));
    }

    // A list that's gone still knows how many matches it had, and its script has let go.
    [Fact]
    public async Task NextMatch_ShouldLeaveTheListAlone_WhenTheListHasBeenClosed()
    {
        var viewer = await OpenAsync();
        await SearchAsync(viewer, "valley");
        await PressResultsAsync(viewer);
        viewer.WaitForAssertion(() => Assert.Single(Matches(viewer)));
        await PressResultsAsync(viewer);

        await viewer.InvokeAsync(() => _controller.NextMatchAsync());
        await SearchAsync(viewer, "ridge");
        await viewer.InvokeAsync(() => _controller.NextMatchAsync());

        Assert.Equal(2, _controller.SearchResult!.Index);
        Assert.Empty(JSInterop.Invocations["scrollToIndex"]);
    }

    [Fact]
    public async Task ResultsTab_ShouldStayOpenUntilTheBarCloses_WhenItsTextIsCleared()
    {
        var viewer = await OpenAsync();
        await SearchAsync(viewer, "ridge");
        await PressResultsAsync(viewer);

        await SearchAsync(viewer, "");
        Assert.Equal("Results", Tabs(viewer).Selected);
        Assert.Empty(Matches(viewer));

        await SearchAsync(viewer, "tower");
        Assert.Contains("No matches", viewer.Find("[data-part=side-panel]").TextContent);

        await viewer.Find("[data-part=search] button[aria-label='Close']").ClickAsync(new MouseEventArgs());
        Assert.Equal(["Pages", "Outline"], Tabs(viewer).Tabs);
        Assert.Equal("Pages", Tabs(viewer).Selected);
    }

    [Fact]
    public async Task ResultsTab_ShouldListTheAppsOwnSearch_WhenTheViewerHasNoFindBar()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowSearch, false)
            .Add(component => component.SidePanelOpen, true));
        Assert.Equal(["Pages", "Outline"], Tabs(viewer).Tabs);

        await viewer.InvokeAsync(() => _controller.SearchAsync("valley"));
        Assert.Equal("Pages", Tabs(viewer).Selected);
        await Tabs(viewer).SelectAsync("Results");

        viewer.WaitForAssertion(() => Assert.Equal(["Page 3 of 3: <mark>Valley</mark>"], Matches(viewer)));
    }

    [Fact]
    public async Task Results_ShouldBeLeftOutButTheControllerStillGiveThem_WhenShowSearchResultsIsOff()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowSearchResults, false)
            .Add(component => component.SidePanelOpen, true));
        await SearchAsync(viewer, "hut");

        var matches = await _controller.GetSearchMatchesAsync(1, 10, Xunit.TestContext.Current.CancellationToken);

        Assert.Null(ResultsButton(viewer));
        Assert.Equal(["Pages", "Outline"], Tabs(viewer).Tabs);
        Assert.Equal([new PdfSearchMatch(1, 2, "The ridge and the Ridge ", "hut", "")], matches);
    }

    [Fact]
    public async Task ResultsButton_ShouldBeLeftOut_WhenTheViewerHasNoSidePanel()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowSidePanel, false));

        Assert.Null(ResultsButton(viewer));
    }
}
