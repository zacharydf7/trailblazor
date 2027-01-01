using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.PdfViewer.Testing;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

/// <summary>The find bar: how it opens, what it searches for, and what it shows.</summary>
public sealed class TbPdfViewerSearchTests : BunitContext
{
    private const string Find = "Find in document";

    private readonly PdfViewerController _controller = new();

    public TbPdfViewerSearchTests()
    {
        this.AddTrailblazor();
        Viewer = Services.AddFakePdfViewer();
        Viewer.PageText = ["Ridge loop", "The ridge and the Ridge hut", "Bridge"];
    }

    private FakePdfViewer Viewer { get; }

    private async Task<IRenderedComponent<TbPdfViewer>> OpenAsync(
        Action<ComponentParameterCollectionBuilder<TbPdfViewer>>? more = null)
    {
        var viewer = Render<TbPdfViewer>(parameters =>
        {
            parameters.Add(component => component.Source, "/a.pdf").Add(component => component.Controller, _controller);
            more?.Invoke(parameters);
        });
        await Viewer.LoadDocumentAsync(pageCount: 3);
        return viewer;
    }

    private async Task<IRenderedComponent<TbPdfViewer>> SearchAsync(string text)
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SearchOpen, true));
        await viewer.Tb().TextField(Find).EnterAsync(text);
        return viewer;
    }

    private static IElement Button(IRenderedComponent<TbPdfViewer> viewer, string name) =>
        viewer.FindAll("button").Single(button => button.GetAttribute("aria-label") == name);

    private static bool IsShown(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.FindAll("[data-part=search]").Count > 0;

    private static string Count(IRenderedComponent<TbPdfViewer> viewer) =>
        viewer.Find("[data-part=search-count]").TextContent.Trim();

    private int Sent(string command) => Viewer.Commands.Count(sent => sent.Name == command);

    private int Selections => JSInterop.Invocations["selectText"].Count;

    [Fact]
    public async Task FindButton_ShouldOpenAndCloseTheBar_WhenClickedTwice()
    {
        List<bool> told = [];
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SearchOpenChanged, told.Add));
        Assert.False(IsShown(viewer));

        await Button(viewer, Find).ClickAsync(new MouseEventArgs());
        Assert.True(IsShown(viewer));
        Assert.Equal("true", Button(viewer, Find).GetAttribute("aria-pressed"));
        Assert.Equal(1, Selections);

        await Button(viewer, Find).ClickAsync(new MouseEventArgs());
        Assert.False(IsShown(viewer));
        Assert.Equal("false", Button(viewer, Find).GetAttribute("aria-pressed"));
        Assert.Equal([true, false], told);
    }

    [Fact]
    public async Task Shortcut_ShouldOpenTheBarAndThenSelectItsText_WhenPressedTwice()
    {
        List<bool> told = [];
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SearchOpenChanged, told.Add));

        await viewer.Tb().Hotkey("Mod+F").PressAsync();
        await viewer.Tb().Hotkey("Mod+F").PressAsync();

        Assert.True(IsShown(viewer));
        Assert.Equal([true], told);
        Assert.Equal(2, Selections);
    }

    [Fact]
    public async Task Bar_ShouldLeaveFocusAlone_WhenItStartsOpen()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SearchOpen, true));

        Assert.True(IsShown(viewer));
        Assert.Equal(0, Selections);
    }

    [Fact]
    public async Task Bar_ShouldFollowTheApp_WhenTheToolbarIsHidden()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowToolbar, false));

        viewer.Render(parameters => parameters.Add(component => component.SearchOpen, true));
        Assert.Equal(1, Selections);
        await viewer.Tb().TextField(Find).EnterAsync("ridge");
        Assert.NotNull(_controller.SearchResult);

        viewer.Render(parameters => parameters.Add(component => component.SearchOpen, false));
        Assert.False(IsShown(viewer));
        viewer.WaitForAssertion(() => Assert.Null(_controller.SearchResult));
    }

    [Fact]
    public async Task Viewer_ShouldOfferNoSearch_WhenShowSearchIsOff()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.ShowSearch, false)
            .Add(component => component.SearchOpen, true));

        Assert.False(IsShown(viewer));
        Assert.DoesNotContain(viewer.FindAll("button"), button => button.GetAttribute("aria-label") == Find);
        Assert.Throws<InvalidOperationException>(() => viewer.Tb().Hotkey("Mod+F").Element);
    }

    [Fact]
    public async Task Bar_ShouldCountTheMatchesAndStepThroughThem_WhenTextIsTyped()
    {
        var viewer = await SearchAsync("ridge");
        Assert.Equal("1 of 4", Count(viewer));

        await Button(viewer, "Next match").ClickAsync(new MouseEventArgs());
        Assert.Equal("2 of 4", Count(viewer));
        Assert.Equal(2, _controller.SearchResult?.Page);

        await Button(viewer, "Previous match").ClickAsync(new MouseEventArgs());
        await Button(viewer, "Previous match").ClickAsync(new MouseEventArgs());
        Assert.Equal("4 of 4", Count(viewer));
    }

    [Fact]
    public async Task Bar_ShouldNarrowTheMatches_WhenMatchCaseAndWholeWordAreOn()
    {
        var viewer = await SearchAsync("ridge");

        await Button(viewer, "Whole word").ClickAsync(new MouseEventArgs());
        Assert.Equal("1 of 3", Count(viewer));
        Assert.Equal("true", Button(viewer, "Whole word").GetAttribute("aria-pressed"));

        await Button(viewer, "Match case").ClickAsync(new MouseEventArgs());
        Assert.Equal("1 of 1", Count(viewer));
        Assert.Equal("true", Button(viewer, "Match case").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task Bar_ShouldSaySoAndOfferNoSteps_WhenNothingMatches()
    {
        var viewer = await SearchAsync("glacier");

        Assert.Equal("No matches", Count(viewer));
        Assert.True(Button(viewer, "Next match").HasAttribute("disabled"));
        Assert.True(Button(viewer, "Previous match").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Bar_ShouldEndTheSearch_WhenItsTextIsCleared()
    {
        var viewer = await SearchAsync("ridge");

        await viewer.Tb().TextField(Find).EnterAsync("");

        Assert.Null(_controller.SearchResult);
        Assert.Equal("", Count(viewer));
        Assert.True(IsShown(viewer));
    }

    [Fact]
    public async Task Enter_ShouldStepForwardAndShiftEnterBack_WhenTheTextHasMatches()
    {
        var viewer = await SearchAsync("ridge");

        await viewer.Tb().Hotkey("Enter").PressAsync();
        await viewer.Tb().Hotkey("Enter").PressAsync();
        Assert.Equal("3 of 4", Count(viewer));

        await viewer.Tb().Hotkey("Shift+Enter").PressAsync();
        Assert.Equal("2 of 4", Count(viewer));
    }

    [Fact]
    public async Task Enter_ShouldSearchForTheTextAgain_WhenTheAppHasSearchedForOther()
    {
        var viewer = await SearchAsync("ridge");
        await viewer.InvokeAsync(() => _controller.SearchAsync("hut"));
        Assert.Equal("", Count(viewer));

        await viewer.Tb().Hotkey("Enter").PressAsync();

        Assert.Equal("ridge", _controller.SearchResult?.Query);
        Assert.Equal("1 of 4", Count(viewer));
    }

    [Theory]
    [InlineData("Escape")]
    [InlineData("Close")]
    public async Task Bar_ShouldEndTheSearchAndGiveFocusToThePages_WhenClosed(string how)
    {
        List<bool> told = [];
        var viewer = await SearchAsync("ridge");
        viewer.Render(parameters => parameters.Add(component => component.SearchOpenChanged, told.Add));

        await (how == "Escape" ? viewer.Tb().Hotkey("Escape").PressAsync()
            : Button(viewer, "Close").ClickAsync(new MouseEventArgs()));

        Assert.False(IsShown(viewer));
        Assert.Null(_controller.SearchResult);
        Assert.Equal([false], told);
        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public async Task Bar_ShouldNotTakeFocusBack_WhenTheAppRendersAsTheSearchEnds()
    {
        var app = Render<AppWithASearchCount>(parameters => parameters.Add(component => component.Controller, _controller));
        await Viewer.LoadDocumentAsync(pageCount: 3);
        var viewer = app.FindComponent<TbPdfViewer>();
        await Button(viewer, Find).ClickAsync(new MouseEventArgs());
        await viewer.Tb().TextField(Find).EnterAsync("ridge");
        var before = Selections;

        await viewer.Tb().Hotkey("Escape").PressAsync();

        viewer.WaitForAssertion(() => Assert.False(IsShown(viewer)));
        Assert.Equal("0", app.Find("output").TextContent);
        Assert.Equal(before, Selections);
    }

    [Fact]
    public async Task NewController_ShouldTakeCommands_WhenSwappedInAsTheBarCloses()
    {
        var viewer = await SearchAsync("ridge");
        var next = new PdfViewerController();

        viewer.Render(parameters => parameters.Add(component => component.Controller, next)
            .Add(component => component.SearchOpen, false));
        await viewer.InvokeAsync(() => next.GoToPageAsync(2)).WaitAsync(TimeSpan.FromSeconds(10),
            Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(1, Sent(nameof(PdfViewerController.ClearSearchAsync)));
        Assert.Null(next.SearchResult);
    }

    [Fact]
    public async Task Bar_ShouldSearchForItsTextAgain_WhenOpenedAgain()
    {
        var viewer = await SearchAsync("ridge");
        await viewer.Tb().Hotkey("Escape").PressAsync();

        await viewer.Tb().Hotkey("Mod+F").PressAsync();

        viewer.WaitForAssertion(() => Assert.Equal("1 of 4", Count(viewer)));
    }

    [Fact]
    public async Task Bar_ShouldSearchTheNewDocument_WhenTheSourceChanges()
    {
        var viewer = await SearchAsync("ridge");

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        Assert.Equal("", Count(viewer));
        Viewer.PageText = ["", "Ridge"];
        await Viewer.LoadDocumentAsync(pageCount: 2);

        viewer.WaitForAssertion(() => Assert.Equal("1 of 1", Count(viewer)));
        Assert.Equal("ridge", viewer.Tb().TextField(Find).Text);
    }

    [Fact]
    public async Task Bar_ShouldWaitForTheDocument_WhenTextIsTypedBeforeItOpens()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf")
            .Add(component => component.SearchOpen, true));
        await viewer.Tb().TextField(Find).EnterAsync("hut");
        Assert.Equal(0, Sent(nameof(PdfViewerController.SearchAsync)));

        await Viewer.LoadDocumentAsync(pageCount: 3);

        viewer.WaitForAssertion(() => Assert.Equal("1 of 1", Count(viewer)));
    }

    [Fact]
    public async Task NewDocument_ShouldLeaveTheAppsOwnSearchAlone_WhenTheBarIsEmpty()
    {
        await OpenAsync(parameters => parameters.Add(component => component.SearchOpen, true)
            .Add(component => component.OnDocumentLoaded, () => _controller.SearchAsync("hut")));

        Assert.Equal("hut", _controller.SearchResult?.Query);
    }

    [Fact]
    public async Task MatchCase_ShouldLeaveTheAppsOwnSearchAlone_WhenTheBarIsEmpty()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SearchOpen, true));
        await viewer.InvokeAsync(() => _controller.SearchAsync("hut"));

        await Button(viewer, "Match case").ClickAsync(new MouseEventArgs());

        Assert.Equal("hut", _controller.SearchResult?.Query);
    }

    [Fact]
    public async Task Labels_ShouldNameTheBarAndItsButtons_WhenGiven()
    {
        var viewer = await OpenAsync(parameters => parameters.Add(component => component.SearchOpen, true)
            .Add(component => component.Labels, new PdfViewerLabels
            {
                Search = "Find text", PreviousMatch = "Back", NextMatch = "On", MatchCase = "Capitals",
                WholeWord = "Words", Results = "Found", CloseSearch = "Done", SearchResult = "{0}/{1}",
            }));
        await viewer.Tb().TextField("Find text").EnterAsync("hut");

        Assert.Equal("Find text", viewer.Find("[data-part=search]").GetAttribute("aria-label"));
        Assert.Equal(["Back", "On", "Capitals", "Words", "Found", "Done"], viewer.FindAll("[data-part=search] button")
            .Select(button => button.GetAttribute("aria-label")));
        Assert.Equal("1/1", Count(viewer));
    }

    // An app that binds the bar and shows how many matches there are.
    private sealed class AppWithASearchCount : ComponentBase
    {
        private bool _open;
        private int _matches;

        [Parameter]
        public PdfViewerController? Controller { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbPdfViewer>(0);
            builder.AddComponentParameter(1, nameof(TbPdfViewer.Source), PdfSource.FromUrl("/a.pdf"));
            builder.AddComponentParameter(2, nameof(TbPdfViewer.Controller), Controller);
            builder.AddComponentParameter(3, nameof(TbPdfViewer.SearchOpen), _open);
            builder.AddComponentParameter(4, nameof(TbPdfViewer.SearchOpenChanged),
                EventCallback.Factory.Create<bool>(this, open => _open = open));
            builder.AddComponentParameter(5, nameof(TbPdfViewer.OnSearchChanged),
                EventCallback.Factory.Create<PdfSearchResult>(this, ShowMatchesAsync));
            builder.CloseComponent();
            builder.OpenElement(6, "output");
            builder.AddContent(7, _matches);
            builder.CloseElement();
        }

        // Renders before the viewer goes on, as it does when the result comes from a browser.
        private async Task ShowMatchesAsync(PdfSearchResult result)
        {
            _matches = result.Total;
            await Task.Yield();
        }
    }
}
