using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbMediaQueryTests : BunitContext
{
    private const string Portrait = "(orientation: portrait)";

    public TbMediaQueryTests()
    {
        this.AddTrailblazor();
    }

    private FakeBrowserService Browser => Services.GetRequiredService<FakeBrowserService>();

    [Fact]
    public async Task Render_ShouldShowWhatFitsTheAnswer_WhenTheQueryStartsAndStopsMatching()
    {
        var cut = RenderQuery(parameters => parameters.Add(query => query.Query, Portrait));
        cut.MarkupMatches("<p>Landscape</p>");

        await cut.InvokeAsync(() => Browser.SetMediaQueryAsync(Portrait, true));
        cut.MarkupMatches("<p>Portrait</p>");
        await cut.InvokeAsync(() => Browser.SetMediaQueryAsync(Portrait, false));

        cut.MarkupMatches("<p>Landscape</p>");
    }

    [Theory]
    [InlineData(null, Breakpoint.Md, 700, true)]
    [InlineData(null, Breakpoint.Md, 768, false)]
    [InlineData(Breakpoint.Md, null, 767, false)]
    [InlineData(Breakpoint.Md, null, 768, true)]
    [InlineData(Breakpoint.Md, Breakpoint.Xl, 1279, true)]
    [InlineData(Breakpoint.Md, Breakpoint.Xl, 1280, false)]
    [InlineData(Breakpoint.Md, Breakpoint.Xl, 700, false)]
    [InlineData(Breakpoint.Xs, null, 320, true)]
    [InlineData(null, Breakpoint.Xs, 320, false)]
    public async Task Render_ShouldMatchTheBreakpointRange_WhenTheWindowIsResized(Breakpoint? from, Breakpoint? below,
        int width, bool matches)
    {
        var cut = RenderQuery(parameters => parameters.Add(query => query.From, from).Add(query => query.Below, below));

        await cut.InvokeAsync(() => Browser.ResizeAsync(width, 800));

        cut.MarkupMatches(matches ? "<p>Portrait</p>" : "<p>Landscape</p>");
    }

    [Fact]
    public async Task MatchesChanged_ShouldBindTheFirstAnswerAndEachChange_WhenTheBrowserReports()
    {
        var reported = new List<bool>();
        var cut = Render<TbMediaQuery>(parameters => parameters.Add(query => query.From, Breakpoint.Md)
            .Bind(query => query.Matches, false, reported.Add));

        // Lg is another breakpoint but still a match, so it raises nothing.
        await cut.InvokeAsync(() => Browser.ResizeAsync(1100, 800));
        await cut.InvokeAsync(() => Browser.ResizeAsync(700, 800));

        Assert.Equal([true, false], reported);
    }

    [Fact]
    public async Task Matches_ShouldReadTheBrowsersAnswer_WhenReadThroughTheComponent()
    {
        var cut = RenderQuery(parameters => parameters.Add(query => query.Query, Portrait));

        await cut.InvokeAsync(() => Browser.SetMediaQueryAsync(Portrait, true));

        Assert.True(cut.Instance.Matches);
    }

    [Fact]
    public async Task Render_ShouldFollowTheNewQueryAlone_WhenTheQueryChanges()
    {
        var browser = new CountingBrowser();
        Services.AddSingleton<IBrowserService>(browser);
        var cut = RenderQuery(parameters => parameters.Add(query => query.Query, Portrait));

        cut.Render(parameters => parameters.Add(query => query.Query, "(hover: none)"));
        await cut.InvokeAsync(() => browser.Fake.SetMediaQueryAsync(Portrait, true));
        cut.MarkupMatches("<p>Landscape</p>");
        await cut.InvokeAsync(() => browser.Fake.SetMediaQueryAsync("(hover: none)", true));

        cut.MarkupMatches("<p>Portrait</p>");
        Assert.Equal(1, browser.Open);
    }

    [Fact]
    public async Task Render_ShouldIgnoreALateReportOnTheOldQuery_WhenItArrivesAfterTheQueryChanged()
    {
        var browser = new CountingBrowser();
        Services.AddSingleton<IBrowserService>(browser);
        var cut = RenderQuery(parameters => parameters.Add(query => query.Query, Portrait));
        cut.Render(parameters => parameters.Add(query => query.Query, "(hover: none)"));

        // A report the browser sent before it stopped observing the old query arrives after the change.
        await cut.InvokeAsync(() => browser.Listeners[Portrait](true));

        cut.MarkupMatches("<p>Landscape</p>");
    }

    [Fact]
    public async Task Render_ShouldKeepOneObservationOpen_WhenTheQueryChangesBeforeTheFirstHasStarted()
    {
        var browser = new CountingBrowser { Starting = new TaskCompletionSource() };
        Services.AddSingleton<IBrowserService>(browser);
        var cut = RenderQuery(parameters => parameters.Add(query => query.Query, Portrait));
        cut.Render(parameters => parameters.Add(query => query.Query, "(hover: none)"));

        await cut.InvokeAsync(() => browser.Starting.SetResult());

        cut.WaitForAssertion(() => Assert.Equal((2, 1), (browser.Started, browser.Open)));
    }

    [Fact]
    public void Dispose_ShouldStopObserving_WhenTheComponentGoesAway()
    {
        var browser = new CountingBrowser();
        Services.AddSingleton<IBrowserService>(browser);
        var host = Render<Host>();
        Assert.Equal(1, browser.Open);

        host.Render(parameters => parameters.Add(page => page.Shown, false));

        Assert.Equal(0, browser.Open);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(true, "<p>Portrait</p>")]
    [InlineData(false, "<p>Landscape</p>")]
    public async Task Render_ShouldRenderWhatInitialMatchesAssumes_WhenRenderedBeforeThePageIsInteractive(
        bool? initial, string expected)
    {
        await using var renderer = new HtmlRenderer(Services, NullLoggerFactory.Instance);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(TbMediaQuery.Below)] = Breakpoint.Md,
            [nameof(TbMediaQuery.InitialMatches)] = initial,
            [nameof(TbMediaQuery.ChildContent)] = Text("<p>Portrait</p>"),
            [nameof(TbMediaQuery.NotMatchedContent)] = Text("<p>Landscape</p>"),
        });

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TbMediaQuery>(parameters)).ToHtmlString());

        Assert.Equal(expected, html);
    }

    [Fact]
    public async Task MatchesChanged_ShouldReachTheErrorBoundary_WhenItThrows()
    {
        var cut = Render<ErrorBoundary>(parameters => parameters
            .Add(boundary => boundary.ErrorContent, error => builder => builder.AddContent(0, error.Message))
            .Add(boundary => boundary.ChildContent, builder =>
            {
                builder.OpenComponent<TbMediaQuery>(0);
                builder.AddComponentParameter(1, nameof(TbMediaQuery.Query), Portrait);
                builder.AddComponentParameter(2, nameof(TbMediaQuery.MatchesChanged),
                    EventCallback.Factory.Create<bool>(this, () => throw new InvalidOperationException("Broken")));
                builder.CloseComponent();
            }));

        await cut.InvokeAsync(() => Browser.SetMediaQueryAsync(Portrait, true));

        cut.MarkupMatches("Broken");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(Portrait, Breakpoint.Md)]
    public void Render_ShouldThrow_WhenGivenNeitherOrBothAQueryAndABreakpoint(string? query, Breakpoint? below)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Render<TbMediaQuery>(parameters => parameters
            .Add(media => media.Query, query).Add(media => media.Below, below)));

        Assert.Contains("not both", exception.Message);
    }

    private IRenderedComponent<TbMediaQuery> RenderQuery(
        Action<ComponentParameterCollectionBuilder<TbMediaQuery>> configure) =>
        Render<TbMediaQuery>(parameters =>
        {
            configure(parameters);
            parameters.Add(query => query.ChildContent, Text("<p>Portrait</p>"))
                .Add(query => query.NotMatchedContent, Text("<p>Landscape</p>"));
        });

    private static RenderFragment Text(string markup) => builder => builder.AddMarkupContent(0, markup);

    // Shows a media query until told not to.
    private sealed class Host : ComponentBase
    {
        [Parameter]
        public bool Shown { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (Shown)
            {
                builder.OpenComponent<TbMediaQuery>(0);
                builder.AddComponentParameter(1, nameof(TbMediaQuery.Query), Portrait);
                builder.CloseComponent();
            }
        }
    }

    // Observes through the kit's fake, keeps each query's last callback, and counts the observations started and those
    // still open; nothing else is needed here. While Starting is unfinished, no query's observation starts.
    private sealed class CountingBrowser : IBrowserService
    {
        public FakeBrowserService Fake { get; } = new();

        public int Started { get; private set; }

        public int Open { get; private set; }

        public Dictionary<string, Func<bool, Task>> Listeners { get; } = [];

        public TaskCompletionSource? Starting { get; init; }

        public async Task<IAsyncDisposable> ObserveBreakpointAsync(Func<Breakpoint, Task> onChange) =>
            Count(await Fake.ObserveBreakpointAsync(onChange));

        public async Task<IAsyncDisposable> ObserveMediaQueryAsync(string query, Func<bool, Task> onChange)
        {
            Listeners[query] = onChange;
            await (Starting?.Task ?? Task.CompletedTask);
            return Count(await Fake.ObserveMediaQueryAsync(query, onChange));
        }

        private Counted Count(IAsyncDisposable observation)
        {
            Started++;
            Open++;
            return new Counted(observation, () => Open--);
        }

        public Task<bool> CopyTextAsync(string text) => throw new NotSupportedException();

        public Task DownloadAsync(Stream content, string fileName, string? contentType = null) =>
            throw new NotSupportedException();

        public Task<bool> SaveAsync(Stream content, string fileName, string? contentType = null) =>
            throw new NotSupportedException();

        public Task<bool> SaveAsync(Stream content, string fileName, SaveFileOptions options) =>
            throw new NotSupportedException();

        public Task<bool> CanPickFolderAsync() => throw new NotSupportedException();

        public Task<IBrowserFolder?> PickFolderAsync() => throw new NotSupportedException();

        public Task<bool> CanPickColorAsync() => throw new NotSupportedException();

        public Task<string?> PickColorAsync() => throw new NotSupportedException();

        public Task ScrollIntoViewAsync(ElementReference element, ScrollAlignment alignment = ScrollAlignment.Nearest,
            bool smooth = false) => throw new NotSupportedException();

        public Task<bool> ScrollToAsync(string selector, ScrollAlignment alignment = ScrollAlignment.Start,
            bool smooth = false) => throw new NotSupportedException();

        public Task ScrollToTopAsync(ElementReference? container = null, bool smooth = false) =>
            throw new NotSupportedException();

        public Task<IAsyncDisposable> LockScrollAsync() => throw new NotSupportedException();

        public Task<TimeZoneInfo?> GetTimeZoneAsync() => throw new NotSupportedException();

        public Task<Viewport> GetViewportAsync() => throw new NotSupportedException();

        public Task<IAsyncDisposable> ObserveViewportAsync(Func<Viewport, Task> onChange) =>
            throw new NotSupportedException();

        private sealed class Counted(IAsyncDisposable observation, Action closed) : IAsyncDisposable
        {
            public async ValueTask DisposeAsync()
            {
                await observation.DisposeAsync();
                closed();
            }
        }
    }
}
