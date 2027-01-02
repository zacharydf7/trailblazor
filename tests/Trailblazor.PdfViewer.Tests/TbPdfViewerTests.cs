using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Trailblazor.PdfViewer.Server;
using Trailblazor.Testing;

namespace Trailblazor.PdfViewer.Tests;

public class TbPdfViewerTests : BunitContext
{
    private const string ModulePath = "./_content/Trailblazor.PdfViewer/tb-pdf-viewer.js";
    private readonly BunitJSModuleInterop _module;
    private readonly BunitJSModuleInterop _bridge;

    /// <summary>The JSON settings Blazor reads interop arguments with.</summary>
    private static readonly System.Text.Json.JsonSerializerOptions InteropJson =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    /// <summary>Stands in for the bytes JavaScript returns, which .NET reads as a stream.</summary>
    private sealed class JsonStream(string json) : IJSStreamReference
    {
        public long Length => json.Length;

        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<Stream>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A file with nothing in it, whose stream never ends over a circuit, so it must not be read.</summary>
    private sealed class EmptyFile : IJSStreamReference
    {
        public long Length => 0;

        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("It was read.");

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>
    /// Stands in for the browser: imports a module whose attach call returns <paramref name="bridge"/> once that task
    /// completes. bUnit's own interop can't hold attach back, and records calls later than they're sent.
    /// </summary>
    private sealed class StubRuntime(Task<IJSObjectReference> bridge) : IJSRuntime, IJSObjectReference
    {
        /// <summary>How many imports of the viewer's script fail first, as when the browser can't load it.</summary>
        public int FailedImports { get; init; }

        /// <summary>The addresses the viewer's script was asked for at.</summary>
        public List<string> Imports { get; } = [];

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier != "import")
            {
                return (TValue)await bridge;
            }

            if (args is [string address, ..] && address.Contains("tb-pdf-viewer.js", StringComparison.Ordinal))
            {
                Imports.Add(address);
                if (Imports.Count <= FailedImports)
                {
                    throw new JSException("Failed to fetch the module.");
                }
            }

            return (TValue)(object)this;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A bridge that records each call as it's made, which is when a real circuit sends it.</summary>
    private sealed class RecordingBridge : IJSObjectReference
    {
        public List<string> Calls { get; } = [];

        /// <summary>The arguments of each call, in the same order as <see cref="Calls"/>.</summary>
        public List<object?[]> Arguments { get; } = [];

        /// <summary>
        /// Holds back the answer to every call of a method until a task completes, like a slow circuit.
        /// </summary>
        public (string Method, Task Answered)? Held { get; set; }

        /// <summary>Holds back the answer to a second method, as <see cref="Held"/> does.</summary>
        public (string Method, Task Answered)? AlsoHeld { get; set; }

        /// <summary>Whether the browser has the region it's asked to select.</summary>
        public bool HasSelectedRegion { get; set; } = true;

        /// <summary>The sequence of the browser's selection after it selects what it's asked to.</summary>
        public long SelectionSequence { get; set; }

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            // The labels every viewer sends once it attaches aren't what these tests check.
            if (identifier == "setLabels")
            {
                return default!;
            }
            Calls.Add(identifier);
            Arguments.Add(args ?? []);
            if (Held is { } held && held.Method == identifier)
            {
                await held.Answered;
            }
            if (AlsoHeld is { } alsoHeld && alsoHeld.Method == identifier)
            {
                await alsoHeld.Answered;
            }
            return identifier == "selectRegionIfPresent"
                ? (TValue)(object)new SelectionApplied(HasSelectedRegion, SelectionSequence)
                : default!;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken,
            object?[]? args) => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>
    /// An application page that owns the list its viewer displays, and keeps a drawn region once its button is
    /// clicked, as a dialog would. Like any component, it renders again after its handlers, which is what sends the
    /// viewer the changed list.
    /// </summary>
    private sealed class DrawingPage : ComponentBase
    {
        private readonly List<PdfRegion> _regions = [];
        private readonly TaskCompletionSource _confirmed = new();
        private PdfViewerOptions _options = new();

        /// <summary>Whether keeping the region also changes an option, which the viewer sends first.</summary>
        [Parameter] public bool ChangeOptionsOnKeep { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, _confirmed.SetResult));
            builder.CloseElement();
            builder.OpenComponent<TbPdfViewer>(2);
            builder.AddComponentParameter(3, nameof(TbPdfViewer.Regions), _regions);
            builder.AddComponentParameter(4, nameof(TbPdfViewer.OnRegionDrawn),
                EventCallback.Factory.Create<RegionDrawnArgs>(this, KeepOnceConfirmedAsync));
            builder.AddComponentParameter(5, nameof(TbPdfViewer.Options), _options);
            builder.CloseComponent();
        }

        private async Task KeepOnceConfirmedAsync(RegionDrawnArgs args)
        {
            await _confirmed.Task;
            _regions.Add(args.Region);
            if (ChangeOptionsOnKeep)
            {
                _options = new() { WheelZoom = false };
            }
        }
    }

    /// <summary>
    /// An application page that binds its selection to its viewer's, and can change its document, regions and
    /// selection in one render.
    /// </summary>
    private sealed class SelectingPage : ComponentBase
    {
        public List<PdfRegion> Regions { get; } = [.. ManyRegions(2)];

        public string? SelectedId { get; set; } = "region-0";

        public string Source { get; set; } = "/a.pdf";

        public void Refresh() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbPdfViewer>(0);
            builder.AddComponentParameter(1, nameof(TbPdfViewer.Source), (PdfSource?)Source);
            builder.AddComponentParameter(2, nameof(TbPdfViewer.Regions), Regions);
            builder.AddComponentParameter(3, nameof(TbPdfViewer.SelectedRegionId), SelectedId);
            builder.AddComponentParameter(4, nameof(TbPdfViewer.SelectedRegionIdChanged),
                EventCallback.Factory.Create<string?>(this, id => SelectedId = id));
            builder.CloseComponent();
        }
    }

    public TbPdfViewerTests()
    {
        // Strict mode fails any JavaScript call a test didn't plan for.
        JSInterop.Mode = JSRuntimeMode.Strict;
        this.AddTrailblazor();
        _module = JSInterop.SetupModule(ModulePath);
        _bridge = _module.SetupModule("attach", _ => true);
        _bridge.SetupVoid(_ => true).SetVoidResult();
        _bridge.Setup<SelectionApplied>("selectRegionIfPresent", _ => true).SetResult(new(true, 0));
    }

    /// <summary>What JavaScript notifies, as the viewer handed it over when attaching.</summary>
    private ViewerNotifications Notifications =>
        Assert.IsType<DotNetObjectReference<ViewerNotifications>>(AttachArgument(1)).Value;

    private object? AttachArgument(int index) => Assert.Single(_module.Invocations["attach"]).Arguments[index];

    // The bridge's calls, leaving out the labels every viewer sends once it attaches.
    private IEnumerable<JSRuntimeInvocation> Commands =>
        _bridge.Invocations.Where(call => call.Identifier != "setLabels");

    private IEnumerable<string> BridgeCalls => Commands.Select(call => call.Identifier);

    /// <summary>Every batch of regions sent to the browser, in order.</summary>
    private IEnumerable<RegionBatch> SentBatches => _bridge.Invocations
        .Where(call => call.Identifier == "applyRegions")
        .Select(call => Assert.IsType<RegionBatch>(call.Arguments[0]));

    /// <summary>Regions on every page, each with its own ID and rectangle.</summary>
    private static PdfRegion[] ManyRegions(int count) =>
    [
        .. Enumerable.Range(0, count)
            .Select(index => new PdfRegion($"region-{index}", null, new PageRect(index, 0, 10, 10))),
    ];

    private static ChangesNotification UserMoved(long sequence, PdfRegion from, PdfRegion to) =>
        new(sequence, new RegionChanges([], [new RegionUpdate(to, from, EditGesture.Move)], []), null);

    [Fact]
    public void TbPdfViewer_ShouldOpenSourceAtInitialPage_WhenFirstRendered()
    {
        Render<TbPdfViewer>(parameters => parameters
            .Add(viewer => viewer.Source, "/a.pdf")
            .Add(viewer => viewer.InitialPage, 3));

        var call = Assert.Single(Commands);
        Assert.Equal("open", call.Identifier);
        Assert.Equal(3, call.Arguments[1]);
    }

    [Fact]
    public void TbPdfViewer_ShouldKeepItsOwnClass_WhenGivenAClassStyleAndAttributes()
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent<TbPdfViewer>(0);
            builder.AddAttribute(1, "class", "guide");
            builder.AddAttribute(2, "style", "height: 480px");
            builder.AddAttribute(3, "data-contract", "yes");
            builder.CloseComponent();
        });

        var root = cut.Find(".tb-pdf-root");
        Assert.Contains("guide", root.ClassList);
        Assert.Equal("height: 480px", root.GetAttribute("style"));
        Assert.Equal("yes", root.GetAttribute("data-contract"));
    }

    [Fact]
    public void TbPdfViewer_ShouldThrow_WhenMoveAndLargeStepModifiersAreTheSame()
    {
        var options = new PdfViewerOptions
        {
            KeyboardMoveModifier = PdfKeyModifier.Control, KeyboardLargeStepModifier = PdfKeyModifier.Control,
        };

        var exception = Assert.Throws<ArgumentException>(() =>
            Render<TbPdfViewer>(parameters => parameters.Add(component => component.Options, options)));

        Assert.Contains(nameof(PdfViewerOptions.KeyboardMoveModifier), exception.Message);
    }

    [Fact]
    public void Layout_ShouldNotBeSent_WhenLeftAtContinuous()
    {
        Render<TbPdfViewer>(parameters => parameters.Add(viewer => viewer.Source, "/a.pdf"));

        Assert.Equal(["open"], BridgeCalls);
    }

    [Fact]
    public void Layout_ShouldBeSentBeforeDocumentOpens_WhenSetToSinglePage()
    {
        Render<TbPdfViewer>(parameters => parameters
            .Add(viewer => viewer.Source, "/a.pdf")
            .Add(viewer => viewer.Layout, PdfLayout.SinglePage));

        Assert.Equal(["setLayout", "open"], BridgeCalls);
        Assert.Equal(PdfLayout.SinglePage, Assert.Single(_bridge.Invocations["setLayout"]).Arguments[0]);
    }

    [Fact]
    public void Spread_ShouldBeSentBeforeDocumentOpensAndOnceEachTime_WhenItChanges()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.Spread, PdfSpread.Pairs));
        var beforeOpening = BridgeCalls.ToArray();

        viewer.Render(parameters => parameters.Add(component => component.Spread, PdfSpread.Pairs));
        viewer.Render(parameters => parameters.Add(component => component.Spread, PdfSpread.PairsWithCover));

        Assert.Equal(["setSpread", "open"], beforeOpening);
        Assert.Equal([PdfSpread.Pairs, PdfSpread.PairsWithCover],
            _bridge.Invocations["setSpread"].Select(call => call.Arguments[0]));
    }

    [Theory]
    [InlineData(PdfSpread.None, "\"none\"")]
    [InlineData(PdfSpread.Pairs, "\"pairs\"")]
    [InlineData(PdfSpread.PairsWithCover, "\"pairs-with-cover\"")]
    public void PdfSpread_ShouldSerializeAsViewerReadsIt_WhenGivenEachSpread(PdfSpread spread, string expected)
    {
        Assert.Equal(expected, System.Text.Json.JsonSerializer.Serialize(spread, InteropJson));
    }

    [Fact]
    public async Task PageCommands_ShouldTurnTheBrowsersPage_WhenCalled()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));
        var token = Xunit.TestContext.Current.CancellationToken;

        await controller.NextPageAsync(token);
        await controller.PreviousPageAsync(token);

        Assert.Equal([true, false], _bridge.Invocations["turnPage"].Select(call => call.Arguments[0]));
    }

    [Fact]
    public void Layout_ShouldBeSentOnceEachTime_WhenItChanges()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Layout,
            PdfLayout.SinglePage));

        viewer.Render(parameters => parameters.Add(component => component.Layout, PdfLayout.SinglePage));
        viewer.Render(parameters => parameters.Add(component => component.Layout, PdfLayout.Continuous));

        var sent = _bridge.Invocations.Where(call => call.Identifier == "setLayout").Select(call => call.Arguments[0]);
        Assert.Equal([PdfLayout.SinglePage, PdfLayout.Continuous], sent);
    }

    [Fact]
    public void KeyboardScope_ShouldBeSentOnce_WhenSetToCapturedElement()
    {
        var scope = new ElementReference("panel");
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.KeyboardScope, scope));

        viewer.Render(parameters => parameters.Add(component => component.KeyboardScope, scope));

        var call = Assert.Single(_bridge.Invocations, call => call.Identifier == "setKeyboardScope");
        Assert.Equal("panel", Assert.IsType<ElementReference>(call.Arguments[0]).Id);
    }

    [Fact]
    public void KeyboardScope_ShouldNotBeSent_WhenElementIsNotCapturedYet()
    {
        Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.KeyboardScope, default(ElementReference)));

        Assert.DoesNotContain("setKeyboardScope", BridgeCalls);
    }

    [Fact]
    public void KeyboardScope_ShouldBeClearedInBrowser_WhenSetBackToNull()
    {
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.KeyboardScope, new ElementReference("panel")));

        viewer.Render(parameters => parameters.Add(component => component.KeyboardScope, (ElementReference?)null));

        var calls = _bridge.Invocations.Where(call => call.Identifier == "setKeyboardScope").ToList();
        Assert.Equal(2, calls.Count);
        Assert.Null(calls[1].Arguments[0]);
    }

    [Fact]
    public void TbPdfViewer_ShouldRenderEmptyHostElement_WhenRendered()
    {
        var viewer = Render<TbPdfViewer>();

        Assert.Empty(viewer.Find("tb-pdf-viewer").Children);
    }

    [Fact]
    public void TbPdfViewer_ShouldNotOpenAnything_WhenSourceIsNull()
    {
        Render<TbPdfViewer>();

        Assert.Empty(Commands);
    }

    [Fact]
    public void TbPdfViewer_ShouldNotReopen_WhenGivenEquivalentSource()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/a.pdf"));

        Assert.Single(Commands);
    }

    [Fact]
    public void TbPdfViewer_ShouldOpenAgain_WhenSourceChanges()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));

        Assert.Equal(["open", "open"], BridgeCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Server")]
    public void TbPdfViewer_ShouldLinkToTheDocument_WhenThePageIsStatic(string? prerenderedFor)
    {
        SetRendererInfo(new RendererInfo(prerenderedFor ?? "Static", isInteractive: false));

        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/files/a.pdf"));

        var link = viewer.Find("a[data-part=fallback]");
        Assert.Equal(("/files/a.pdf", "Open the PDF"), (link.GetAttribute("href"), link.TextContent));
        Assert.Empty(viewer.FindAll("[role=toolbar]"));
    }

    [Fact]
    public void TbPdfViewer_ShouldShowNoLink_WhenInteractive()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/files/a.pdf"));

        Assert.Empty(viewer.FindAll("[data-part=fallback]"));
    }

    [Theory]
    [InlineData("https://example.com/a.pdf")]
    [InlineData("a.pdf?name=b:c")]
    public void TbPdfViewer_ShouldLinkToTheDocument_WhenTheStaticSourceIsAWebUrl(string url)
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, url));

        Assert.Equal(url, viewer.Find("a[data-part=fallback]").GetAttribute("href"));
    }

    [Theory]
    [InlineData("data:application/pdf;base64,JVBERi0xLjcK")]
    [InlineData("javascript:alert(1)")]
    [InlineData(" javascript:alert(1)")]
    public void TbPdfViewer_ShouldShowNoLink_WhenTheStaticSourceHasAnotherScheme(string url)
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, url));

        Assert.Empty(viewer.FindAll("[data-part=fallback]"));
    }

    [Fact]
    public void TbPdfViewer_ShouldShowNoLink_WhenTheStaticSourceIsALocalFile()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, PdfSource.FromFileInput(new ElementReference("input"))));

        Assert.Empty(viewer.FindAll("[data-part=fallback]"));
    }

    [Fact]
    public void TbPdfViewer_ShouldThrowNamingTheEndpoint_WhenGivenAStreamSourceWithoutIt()
    {
        var source = PdfSource.FromStream(_ => Task.FromResult<Stream>(new MemoryStream()));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, source)));

        Assert.Contains("MapPdfViewerStreams", exception.Message);
    }

    [Fact]
    public async Task DocumentLoaded_ShouldLogAWarningWithoutTheQuery_WhenTheBrowserLoadedTheWholeFile()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbPdfViewer>>(new FakeLogger<TbPdfViewer>(logs));
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.Source, "/files/a.pdf?token=secret"));

        await viewer.InvokeAsync(() =>
            Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1, LoadedWholeSize: 400_000)));

        var warning = Assert.Single(logs.GetSnapshot());
        Assert.Equal((LogLevel.Warning, 49900), (warning.Level, warning.Id.Id));
        Assert.Contains("all 400000 bytes of /files/a.pdf before", warning.Message);
        Assert.DoesNotContain("secret", warning.Message);
    }

    [Fact]
    public async Task DocumentLoaded_ShouldLogThatTheStreamCantSeek_WhenAStreamSourceLoadedWhole()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbPdfViewer>>(new FakeLogger<TbPdfViewer>(logs));
        Services.AddPdfViewerStreams();
        var source = PdfSource.FromStream(_ => Task.FromResult<Stream>(new MemoryStream()));
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, source));

        await viewer.InvokeAsync(() =>
            Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1, LoadedWholeSize: 400_000)));

        var warning = Assert.Single(logs.GetSnapshot());
        Assert.Equal(49901, warning.Id.Id);
        Assert.Contains("can't seek", warning.Message);
    }

    [Fact]
    public async Task DocumentLoaded_ShouldLogNothing_WhenTheBrowserLoadedInRanges()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<TbPdfViewer>>(new FakeLogger<TbPdfViewer>(logs));
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/files/a.pdf"));

        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));

        Assert.Empty(logs.GetSnapshot());
    }

    [Fact]
    public async Task DocumentLoaded_ShouldShowTheErrorBoundarysContent_WhenTheAppsHandlerThrows()
    {
        var cut = Render(builder =>
        {
            builder.OpenComponent<ErrorBoundary>(0);
            builder.AddAttribute(1, nameof(ErrorBoundary.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<TbPdfViewer>(0);
                inner.AddAttribute(1, nameof(TbPdfViewer.Source), PdfSource.FromUrl("/a.pdf"));
                inner.AddAttribute(2, nameof(TbPdfViewer.OnDocumentLoaded), EventCallback.Factory
                    .Create<DocumentLoadedArgs>(this, _ => throw new InvalidOperationException("The handler failed.")));
                inner.CloseComponent();
            }));
            builder.AddAttribute(2, nameof(ErrorBoundary.ErrorContent), (RenderFragment<Exception>)(failure =>
                content => content.AddContent(0, failure.Message)));
            builder.CloseComponent();
        });

        // The script's call still gets its answer.
        await cut.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));

        Assert.Equal("The handler failed.", cut.Markup);
    }

    [Fact]
    public async Task PasswordRequired_ShouldGiveUpTheQuestion_WhenTheAppsHandlerThrows()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf")
            .Add(component => component.ShowPasswordPrompt, false)
            .Add(component => component.OnPasswordRequired, (PasswordRequiredArgs _) => throw new FormatException()));

        await viewer.InvokeAsync(() => Notifications.NotifyPasswordRequired(new PasswordRequiredArgs(false)));

        Assert.Contains("cancelPassword", BridgeCalls);
        Assert.IsType<FormatException>(await Renderer.UnhandledException);
    }

    [Fact]
    public void DocumentLoadedNotification_ShouldReadTheWholeFilesSize_WhenDeserializedFromBridgeNotification()
    {
        var notification = System.Text.Json.JsonSerializer.Deserialize<DocumentLoadedNotification>(
            """{"pageCount":3,"page":1,"loadedWholeSize":400000}""", InteropJson);

        Assert.Equal(new DocumentLoadedNotification(3, 1, 400_000), notification);
    }

    [Fact]
    public void Toolbar_ShouldNotRender_WhenShowToolbarIsFalse()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.ShowToolbar, false));

        Assert.Empty(viewer.FindAll("[role=toolbar]"));
    }

    [Fact]
    public async Task Toolbar_ShouldShowPositionTheViewerReports_WhenDocumentLoads()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.InitialPage, 9));

        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 5)));

        Assert.Equal(5, viewer.Tb().NumberField("Page").Value);
        Assert.Equal("of 5", viewer.Find(".tb-pdf-page-status").TextContent);
    }

    [Fact]
    public async Task Toolbar_ShouldDisablePreviousButton_WhenOnFirstPage()
    {
        var viewer = Render<TbPdfViewer>();

        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));

        Assert.True(viewer.Find("[aria-label='Previous page']").HasAttribute("disabled"));
        Assert.False(viewer.Find("[aria-label='Next page']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task NextButton_ShouldGoToFollowingPage_WhenClicked()
    {
        var viewer = Render<TbPdfViewer>();
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));

        await viewer.Find("[aria-label='Next page']").ClickAsync(new());

        var call = Assert.Single(Commands);
        Assert.Equal("turnPage", call.Identifier);
        Assert.Equal(true, call.Arguments[0]);
    }

    [Fact]
    public async Task RotateButton_ShouldSendQuarterTurn_WhenClicked()
    {
        var viewer = Render<TbPdfViewer>();
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));

        await viewer.Find("[aria-label='Rotate clockwise']").ClickAsync(new());

        var call = Assert.Single(Commands);
        Assert.Equal("rotateBy", call.Identifier);
        Assert.Equal(90, call.Arguments[0]);
    }

    [Fact]
    public async Task OnRegionsChanged_ShouldReceiveWhatUserChanged_WhenBridgeNotifies()
    {
        RegionsChangedArgs? received = null;
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnRegionsChanged, args => received = args));
        var previous = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));
        var update = new RegionUpdate(previous with { Rect = new PageRect(5, 2, 3, 4) }, previous, EditGesture.Move);
        var drawn = new PdfRegion("b", null, new PageRect(1, 1, 9, 9));
        var removed = new PdfRegion("c", 2, new PageRect(1, 1, 9, 9));
        var changes = new ChangesNotification(7, new RegionChanges([drawn], [update], [removed]), null);

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(changes));

        Assert.Equal(7, received!.Sequence);
        Assert.Equal([drawn], received.Added);
        Assert.Equal([update], received.Updated);
        Assert.Equal([removed], received.Removed);
    }

    [Fact]
    public async Task OnSelectionChanged_ShouldReceiveSelection_WhenBridgeNotifies()
    {
        SelectionChangedArgs? received = null;
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnSelectionChanged, args => received = args));
        var changes = new ChangesNotification(4, null, new SelectionState(ChangeOrigin.Api, "b", 2));

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(changes));

        Assert.Equal(new SelectionChangedArgs(4, ChangeOrigin.Api, "b", 2), received);
    }

    [Fact]
    public void ChangesNotification_ShouldReadRegionChangesAndSelection_WhenDeserializedFromBridge()
    {
        const string json = """
            {"sequence":3,
             "regions":{"added":[],"removed":[],"updated":[{"gesture":"nudge",
               "region":{"id":"a","page":null,"rect":{"x":2,"y":2,"width":3,"height":4},"shape":"rect","locked":false,
                         "selectable":true,"hidden":false},
               "previous":{"id":"a","page":null,"rect":{"x":1,"y":2,"width":3,"height":4},"shape":"rect","locked":false,
                           "selectable":true,"hidden":false}}]},
             "selection":{"origin":"api","primaryId":"b","count":2}}
            """;

        var notification = System.Text.Json.JsonSerializer.Deserialize<ChangesNotification>(json, InteropJson)!;

        var update = Assert.Single(notification.Regions!.Updated);
        Assert.Equal(EditGesture.Nudge, update.Gesture);
        Assert.Null(update.Region.Page);
        Assert.Equal(new PageRect(1, 2, 3, 4), update.Previous.Rect);
        Assert.Equal(new PageRect(2, 2, 3, 4), update.Region.Rect);
        Assert.Equal(new SelectionState(ChangeOrigin.Api, "b", 2), notification.Selection);
    }

    [Fact]
    public async Task GetSelectedRegionIdsAsync_ShouldReadIdsFromStream_WhenViewerHasSelection()
    {
        _bridge.Setup<IJSStreamReference>("getSelectedRegionIds").SetResult(new JsonStream("""["a","b"]"""));
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var ids = await controller.GetSelectedRegionIdsAsync(Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(["a", "b"], ids);
    }

    [Fact]
    public async Task Controller_ShouldReadTheDocumentsDetailsFromStreams_WhenTheScriptAnswers()
    {
        var cancellation = Xunit.TestContext.Current.CancellationToken;
        _bridge.Setup<IJSStreamReference>("getOutline").SetResult(new JsonStream(
            """[{"title":"Chapter 1","page":1,"items":[{"title":"Trail map","page":null,"items":[]}]}]"""));
        _bridge.Setup<IJSStreamReference>("getProperties").SetResult(new JsonStream("""
            {"title":"Trail guide","author":null,"subject":null,"keywords":null,"creator":null,"producer":"Trail PDF",
             "created":"2027-01-05T09:30:00+02:00","modified":null,"pdfVersion":"1.7","fileSize":1480}
            """));
        _bridge.Setup<IJSStreamReference>("getAttachments").SetResult(new JsonStream(
            """[{"id":"a","fileName":"peaks.csv","description":null}]"""));
        _bridge.Setup<IJSStreamReference>("getLayers").SetResult(new JsonStream(
            """
            [{"id":null,"name":"Map","visible":true,"items":[{"id":"7R","name":"Roads","visible":true,"items":[]}]}]
            """));
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var outline = await controller.GetOutlineAsync(cancellation);
        var properties = await controller.GetPropertiesAsync(cancellation);
        var attachments = await controller.GetAttachmentsAsync(cancellation);
        var layers = await controller.GetLayersAsync(cancellation);

        Assert.Equal(("Chapter 1", 1, "Trail map"), (outline[0].Title, outline[0].Page, outline[0].Items[0].Title));
        Assert.Equal(new PdfDocumentProperties
        {
            Title = "Trail guide", Producer = "Trail PDF", PdfVersion = "1.7", FileSize = 1480,
            Created = new DateTimeOffset(2027, 1, 5, 9, 30, 0, TimeSpan.FromHours(2)),
        }, properties);
        Assert.Equal([new PdfAttachment("a", "peaks.csv", null)], attachments);
        var map = Assert.Single(layers);
        Assert.Equal((null, "Map", true), (map.Id, map.Name, map.Visible));
        Assert.Equal(("7R", "Roads", true), (map.Items[0].Id, map.Items[0].Name, map.Items[0].Visible));
    }

    [Fact]
    public async Task GetOutlineAsync_ShouldThrowAJSException_WhenTheOutlineIsNestedTooDeep()
    {
        const int levels = 40;
        _bridge.Setup<IJSStreamReference>("getOutline").SetResult(new JsonStream(string.Concat(
            string.Concat(Enumerable.Repeat("""[{"title":"Chapter","page":1,"items":""", levels)), "[]",
            string.Concat(Enumerable.Repeat("}]", levels)))));
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await Assert.ThrowsAsync<JSException>(() =>
            controller.GetOutlineAsync(Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Details_ShouldBeReportedAsAFailedCommand_WhenTheyCannotBeRead()
    {
        _bridge.Setup<IJSStreamReference>("getOutline").SetResult(new JsonStream("[]"));
        _bridge.Setup<string>("thumbnail", _ => true).SetResult("blob:page");
        _bridge.Setup<IJSStreamReference>("getAttachments").SetException(new JSException("Gone"));
        _bridge.Setup<IJSStreamReference>("getLayers").SetException(new JSException("Gone"));
        _bridge.Setup<IJSStreamReference>("getProperties").SetResult(new JsonStream("""{"created":"soon"}"""));
        var errors = new List<PdfError>();
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.OnError, errors.Add));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));

        await viewer.Find("[aria-label='Document properties']").ClickAsync(new MouseEventArgs());
        await viewer.Find("[aria-label='Pages and outline']").ClickAsync(new MouseEventArgs());

        Assert.All(errors, error => Assert.Equal((PdfErrorCode.Command, false), (error.Code, error.DocumentClosed)));
        Assert.Equal(["The document's properties can't be read.", "The document's attached files can't be read.",
            "The document's layers can't be read."], errors.Select(error => error.Message));
        Assert.Empty(viewer.FindAll("[data-part=properties]"));
        Assert.Equal(["Pages", "Outline"], viewer.Tb().Tabs("Pages and outline").Tabs);
    }

    [Fact]
    public async Task SidePanel_ShouldReadAgainWhatItCouldNot_WhenTheMissingPartsOfTheDocumentLoad()
    {
        string[] reads = ["getOutline", "getAttachments", "getLayers"];
        foreach (var read in reads)
        {
            _bridge.Setup<IJSStreamReference>(read).SetException(new JSException("Offline"));
        }
        _bridge.Setup<string>("thumbnail", _ => true).SetException(new JSException("Offline"));
        var viewer = Render<TbPdfViewer>();
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));
        await viewer.Find("[aria-label='Pages and outline']").ClickAsync(new MouseEventArgs());
        Assert.Empty(viewer.FindAll(".tb-pdf-thumbnail img"));
        Assert.Equal(["Pages", "Outline"], viewer.Tb().Tabs("Pages and outline").Tabs);

        _bridge.Setup<IJSStreamReference>("getOutline").SetResult(
            new JsonStream("""[{"title":"Ridge","page":2,"items":[]}]"""));
        _bridge.Setup<IJSStreamReference>("getAttachments").SetResult(
            new JsonStream("""[{"id":"a","fileName":"peaks.csv","description":null}]"""));
        _bridge.Setup<IJSStreamReference>("getLayers").SetResult(
            new JsonStream("""[{"id":"7R","name":"Roads","visible":true,"items":[]}]"""));
        _bridge.Setup<string>("thumbnail", _ => true).SetResult("blob:page");
        await viewer.InvokeAsync(Notifications.NotifyRecovered);
        var readsNeeded = Reads();
        await viewer.InvokeAsync(Notifications.NotifyRecovered);

        Assert.NotEmpty(viewer.FindAll(".tb-pdf-thumbnail img"));
        Assert.Equal(["Pages", "Outline", "Attachments", "Layers"], viewer.Tb().Tabs("Pages and outline").Tabs);
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");
        Assert.Contains("Ridge", viewer.Markup);
        Assert.Equal(readsNeeded, Reads());

        int Reads() => _bridge.Invocations.Count(call => call.Identifier is "thumbnail" || reads.Contains(call.Identifier));
    }

    [Fact]
    public async Task SidePanel_ShouldShowTheNewOutline_WhenTheLastOneArrivesAfterAReload()
    {
        static JsonStream Outline(string title) => new($$"""[{"title":"{{title}}","page":1,"items":[]}]""");
        _bridge.Setup<string>("thumbnail", _ => true).SetResult("blob:page");
        var late = _bridge.Setup<IJSStreamReference>("getOutline");
        var controller = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller)
            .Add(component => component.Source, "/guide.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));
        await viewer.Find("[aria-label='Pages and outline']").ClickAsync(new MouseEventArgs());
        await viewer.Tb().Tabs("Pages and outline").SelectAsync("Outline");

        await controller.ReloadAsync();
        _bridge.Setup<IJSStreamReference>("getOutline").SetResult(Outline("New"));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));
        late.SetResult(Outline("Old"));
        await viewer.InvokeAsync(() => { });

        Assert.Equal(["New"], viewer.FindAll("[role=treeitem]").Select(entry => entry.TextContent.Trim()));
    }

    [Fact]
    public async Task CopyAttachmentToAsync_ShouldFinishWithoutReading_WhenTheFileIsEmpty()
    {
        _bridge.Setup<IJSStreamReference>("getAttachmentData", "a").SetResult(new EmptyFile());
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));
        using var copy = new MemoryStream();

        await controller.CopyAttachmentToAsync("a", copy, cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(0, copy.Length);
    }

    [Fact]
    public void PdfError_ShouldReadCodeAndDocumentClosed_WhenDeserializedFromViewerEvent()
    {
        const string json = """{"code":"password-required","message":"No password given","documentFailed":true}""";

        var error = System.Text.Json.JsonSerializer.Deserialize<PdfError>(json, InteropJson);

        var expected = new PdfError(PdfErrorCode.PasswordRequired, "No password given", DocumentClosed: true);
        Assert.Equal(expected, error);
    }

    [Fact]
    public void PdfRegion_ShouldReadApplicationFields_WhenDeserializedFromViewerEvent()
    {
        const string json = """
            {"id":"a","page":1,"rect":{"x":1,"y":2,"width":3,"height":4},"shape":"rect","kind":"heading",
             "locked":false,"selectable":true,"hidden":true,"cssClass":"emphasized","appData":{"section":"3"}}
            """;

        var region = System.Text.Json.JsonSerializer.Deserialize<PdfRegion>(json, InteropJson)!;

        Assert.Equal(("heading", true, "emphasized"), (region.Kind, region.Hidden, region.CssClass));
        Assert.Equal(new Dictionary<string, string> { ["section"] = "3" }, region.AppData);
    }

    [Fact]
    public void PdfViewerOptions_ShouldLeaveSelectOnCreateOff_WhenNotSet()
    {
        Assert.False(new PdfViewerOptions().SelectOnCreate);
    }

    [Fact]
    public void PdfRegion_ShouldSendOnlyFieldsThatHaveValues_WhenSerialized()
    {
        var region = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4))
        {
            Kind = "heading", Hidden = true, EditableWhenReadOnly = true,
            AppData = new Dictionary<string, string> { ["section"] = "3" },
        };

        using var json = System.Text.Json.JsonSerializer.SerializeToDocument(region, InteropJson);

        var sent = json.RootElement.EnumerateObject().Select(property => property.Name).ToHashSet();
        Assert.Superset(new HashSet<string> { "kind", "hidden", "editableWhenReadOnly", "appData" }, sent);
        Assert.Empty(sent.Intersect(["label", "cssClass", "style"]));
        Assert.Equal("3", json.RootElement.GetProperty("appData").GetProperty("section").GetString());
    }

    [Fact]
    public void PdfRegion_ShouldSendFocusOrder_WhenSerialized()
    {
        var region = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4)) { FocusOrder = 3 };

        using var json = System.Text.Json.JsonSerializer.SerializeToDocument(region, InteropJson);

        Assert.Equal(3, json.RootElement.GetProperty("focusOrder").GetInt32());
    }

    [Fact]
    public void PdfRegion_ShouldSendAndReadItsShape_WhenSerialized()
    {
        var line = new PdfRegion("a", 1, new PageRect(1, 2, 0, 4)) { Shape = PdfRegionShape.Line };

        var json = System.Text.Json.JsonSerializer.Serialize(line, InteropJson);

        Assert.Contains("\"shape\":\"line\"", json);
        Assert.Equal(line, System.Text.Json.JsonSerializer.Deserialize<PdfRegion>(json, InteropJson));
    }

    [Fact]
    public void PdfRegion_ShouldSendAndReadItsGuides_WhenSerialized()
    {
        var table = new PdfRegion("a", 1, new PageRect(1, 2, 30, 40))
        {
            Guides =
            [
                new(PdfGuideAxis.Vertical, 0.25),
                new(PdfGuideAxis.Horizontal, 0.5) { LineStyle = PdfBorderStyle.Dashed },
            ],
        };

        var json = System.Text.Json.JsonSerializer.Serialize(table, InteropJson);

        Assert.Contains("""
            "guides":[{"axis":"vertical","fraction":0.25},{"axis":"horizontal","fraction":0.5,"lineStyle":"dashed"}]
            """, json);
        Assert.Equal(table, System.Text.Json.JsonSerializer.Deserialize<PdfRegion>(json, InteropJson));
    }

    [Fact]
    public void PdfRegion_ShouldLeaveOutGuides_WhenItHasNone()
    {
        var region = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));

        var json = System.Text.Json.JsonSerializer.Serialize(region, InteropJson);

        Assert.DoesNotContain("guides", json);
    }

    [Fact]
    public void PageInfo_ShouldReadRotationInDegrees_WhenDeserializedFromViewer()
    {
        var info = System.Text.Json.JsonSerializer.Deserialize<PageInfo>(
            """{"page":3,"label":null,"width":400,"height":500,"rotation":90}""", InteropJson);

        Assert.Equal(new PageInfo(3, null, 400, 500, PageRotation.Clockwise90), info);
    }

    [Fact]
    public async Task GetPageInfoAsync_ShouldReturnWhatViewerReports_WhenCalled()
    {
        var expected = new PageInfo(3, "iii", 400, 500, PageRotation.Clockwise90);
        _bridge.Setup<PageInfo>("getPageInfo", 3).SetResult(expected);
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var info = await controller.GetPageInfoAsync(3, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(expected, info);
    }

    [Fact]
    public async Task SearchAsync_ShouldSendQueryAndOptionsAndReturnResult_WhenCalled()
    {
        var options = new PdfSearchOptions { CaseSensitive = true, WholeWord = true };
        var expected = new PdfSearchResult("Total", 4, 17, 9);
        _bridge.Setup<PdfSearchResult>("search", "Total", options).SetResult(expected);
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var result = await controller.SearchAsync("Total", options, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task SearchAsync_ShouldSendNullOptions_WhenNoneAreGiven()
    {
        var expected = new PdfSearchResult("total", 1, 2, 1);
        _bridge.Setup<PdfSearchResult>("search", "total", null).SetResult(expected);
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var result = await controller.SearchAsync("total",
            cancellationToken: Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task SearchAsync_ShouldThrowAndSendNothing_WhenQueryIsNull()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await Assert.ThrowsAsync<ArgumentNullException>(() => controller.SearchAsync(null!,
            cancellationToken: Xunit.TestContext.Current.CancellationToken));

        Assert.Empty(Commands);
    }

    [Theory]
    [InlineData("nextMatch")]
    [InlineData("previousMatch")]
    [InlineData("goToMatch")]
    public async Task MatchStep_ShouldReturnWhatViewerReports_WhenCalled(string method)
    {
        var expected = new PdfSearchResult("total", 2, 3, 5);
        _bridge.Setup<PdfSearchResult>(method, _ => true).SetResult(expected);
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));
        var token = Xunit.TestContext.Current.CancellationToken;

        var result = await (method switch
        {
            "nextMatch" => controller.NextMatchAsync(token),
            "previousMatch" => controller.PreviousMatchAsync(token),
            _ => controller.GoToMatchAsync(2, token),
        });

        Assert.Equal(expected, result);
        Assert.Equal(method == "goToMatch" ? [2] : [], _bridge.Invocations[method].Single().Arguments);
    }

    [Fact]
    public async Task GetSearchMatchesAsync_ShouldReadTheMatchesFromAStream_WhenTheScriptAnswers()
    {
        _bridge.Setup<IJSStreamReference>("getSearchMatches", 21, 20).SetResult(new JsonStream(
            """[{"index":21,"page":4,"before":"…the ","text":"total","after":" is"}]"""));
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var matches = await controller.GetSearchMatchesAsync(21, 20, Xunit.TestContext.Current.CancellationToken);

        Assert.Equal([new PdfSearchMatch(21, 4, "…the ", "total", " is")], matches);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, -1)]
    public async Task GetSearchMatchesAsync_ShouldThrow_WhenTheRangeCannotBe(int start, int count) =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            new PdfViewerController().GetSearchMatchesAsync(start, count, Xunit.TestContext.Current.CancellationToken));

    [Fact]
    public async Task ClearSearchAsync_ShouldSendClearSearch_WhenCalled()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await controller.ClearSearchAsync();

        Assert.Equal(["clearSearch"], BridgeCalls);
    }

    [Fact]
    public async Task OnSearchChanged_ShouldReceiveResultAndControllerShouldTrackIt_WhenBridgeNotifies()
    {
        var controller = new PdfViewerController();
        var received = new List<PdfSearchResult>();
        var changes = 0;
        controller.StateChanged += () => changes++;
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, controller)
            .Add(component => component.OnSearchChanged, received.Add));
        var found = new PdfSearchResult("total", 4, 17, 9);

        await viewer.InvokeAsync(() => Notifications.NotifySearchChanged(found));
        var tracked = controller.SearchResult;
        await viewer.InvokeAsync(() => Notifications.NotifySearchChanged(new PdfSearchResult("", 0, 0, null)));

        Assert.Equal(found, tracked);
        Assert.Null(controller.SearchResult);
        Assert.Equal([found, new PdfSearchResult("", 0, 0, null)], received);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Controller_ShouldForgetSearch_WhenNewSourceIsOpening()
    {
        var controller = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, controller)
            .Add(component => component.Source, "/a.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifySearchChanged(new PdfSearchResult("total", 1, 1, 1)));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));

        Assert.Null(controller.SearchResult);
    }

    [Fact]
    public void PdfSearchResult_ShouldReadNullPage_WhenDeserializedFromViewer()
    {
        var result = System.Text.Json.JsonSerializer.Deserialize<PdfSearchResult>(
            """{"query":"","index":0,"total":0,"page":null}""", InteropJson);

        Assert.Equal(new PdfSearchResult("", 0, 0, null), result);
    }

    [Fact]
    public void PdfSearchOptions_ShouldSerializeAsViewerReadsThem_WhenSent()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new PdfSearchOptions { WholeWord = true }, InteropJson);

        Assert.Equal("""{"caseSensitive":false,"wholeWord":true}""", json);
    }

    [Fact]
    public async Task SelectRegionAsync_ShouldSendEmptySelection_WhenGivenNull()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await controller.SelectRegionAsync(null);

        var call = Assert.Single(Commands);
        Assert.Equal("selectRegions", call.Identifier);
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<string>>(call.Arguments[0]));
    }

    [Fact]
    public async Task OnError_ShouldReceiveCodeAndMessage_WhenBridgeNotifies()
    {
        PdfError? received = null;
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnError, error => received = error));
        var error = new PdfError(PdfErrorCode.InvalidPdf, "Bad file", DocumentClosed: true);

        await viewer.InvokeAsync(() => Notifications.NotifyError(error));

        Assert.Equal(error, received);
    }

    [Theory]
    [InlineData("Zoom out")]
    [InlineData("Zoom in")]
    [InlineData("Rotate clockwise")]
    public async Task ToolbarButton_ShouldBeEnabledOnlyWithDocument_WhenRendered(string label)
    {
        var viewer = Render<TbPdfViewer>();

        Assert.True(viewer.Find($"[aria-label='{label}']").HasAttribute("disabled"));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));
        Assert.False(viewer.Find($"[aria-label='{label}']").HasAttribute("disabled"));
    }

    [Fact]
    public void Toolbar_ShouldSayNoDocument_WhenNothingIsOpen()
    {
        var viewer = Render<TbPdfViewer>();

        Assert.Equal("No document", viewer.Find(".tb-pdf-page-status").TextContent);
    }

    [Fact]
    public async Task Toolbar_ShouldUseTheLabels_WhenGivenSome()
    {
        var labels = new PdfViewerLabels { Page = "Seite", PageCount = "von {0}", ZoomIn = "Größer", FitWidth = "Breite" };
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Labels, labels));

        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 2)));
        await viewer.InvokeAsync(() => Notifications.NotifyZoomChanged(new ZoomChangedArgs(1, PdfZoomMode.FitWidth)));

        Assert.Equal(2, viewer.Tb().NumberField("Seite").Value);
        Assert.Equal("von 5", viewer.Find(".tb-pdf-page-status").TextContent);
        Assert.Single(viewer.FindAll("[aria-label='Größer']"));
        Assert.Equal("Breite", viewer.Tb().Select("Zoom").Text);
    }

    [Fact]
    public void Toolbar_ShouldUseTheAppsText_WhenALabelIsLeftNull()
    {
        Services.Configure<TrailblazorOptions>(options => options.Strings[TbStrings.PdfViewerNoDocument] = "Rien");

        var viewer = Render<TbPdfViewer>();

        Assert.Equal("Rien", viewer.Find(".tb-pdf-page-status").TextContent);
    }

    [Fact]
    public void TbPdfViewer_ShouldSendTheScriptItsLabels_WhenAttached()
    {
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Labels,
            new PdfViewerLabels { PageOf = "Seite {0} von {1}" }));

        var sent = Assert.IsType<ViewerLabelTexts>(
            Assert.Single(_bridge.Invocations, call => call.Identifier == "setLabels").Arguments[0]);
        Assert.Equal(new ViewerLabelTexts("PDF viewer", "Seite {0} von {1}", "Page {0} couldn't be shown.",
            "Retry", "Regions on page {0}", "Region {0} on page {1}", "{0} moved to {1}, {2}", "{0} resized to {1} by {2}", "{0} of {1}", "No matches",
            "Link to {0}", "Go to page {0}", "Note", "Note by {0}",
            "Drawing a region on page {0}. Arrow keys move it, Shift with arrow keys resizes it, Enter keeps it and "
                + "Escape cancels.", "New region", "Drawing canceled", "Region drawn",
            "Click where it goes, or press Escape to cancel.", "Full screen on", "Full screen off"),
            sent);
    }

    [Fact]
    public void TbPdfViewer_ShouldSendTheLabelsAgain_WhenTheyChange()
    {
        var viewer = Render<TbPdfViewer>();

        viewer.Render(parameters => parameters.Add(component => component.Labels,
            new PdfViewerLabels { NoMatches = "Nichts gefunden" }));

        var sent = _bridge.Invocations.Where(call => call.Identifier == "setLabels")
            .Select(call => Assert.IsType<ViewerLabelTexts>(call.Arguments[0]).NoMatches);
        Assert.Equal(["No matches", "Nichts gefunden"], sent);
    }

    [Fact]
    public async Task Toolbar_ShouldResetPosition_WhenOpeningDocumentFails()
    {
        var viewer = Render<TbPdfViewer>();
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));

        var error = new PdfError(PdfErrorCode.InvalidPdf, "Bad file", DocumentClosed: true);
        await viewer.InvokeAsync(() => Notifications.NotifyError(error));

        Assert.Equal("Couldn't open the document", viewer.Find(".tb-pdf-page-status").TextContent);
    }

    [Fact]
    public async Task Viewer_ShouldSayWhereTheDocumentStands_WhenOneLoadsFailsAndIsTakenAway()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));
        AssertStands("Loading…", loading: true);

        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));
        AssertStands("of 5", loading: false);

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        AssertStands("Loading…", loading: true);

        await viewer.InvokeAsync(() => Notifications.NotifyError(
            new PdfError(PdfErrorCode.Network, "Missing", DocumentClosed: true)));
        AssertStands("Couldn't open the document", loading: false, failed: true);

        viewer.Render(parameters => parameters.Add(component => component.Source, "/c.pdf"));
        AssertStands("Loading…", loading: true);

        viewer.Render(parameters => parameters.Add(component => component.Source, (string?)null));
        AssertStands("No document", loading: false);

        // The message is over the pages too, since an app can hide the toolbar.
        void AssertStands(string status, bool loading, bool failed = false)
        {
            Assert.Equal(status, viewer.Find(".tb-pdf-page-status").TextContent);
            Assert.Equal(failed ? [status] : [],
                viewer.FindAll(".tb-pdf-body [data-part=open-failed] > span").Select(message => message.TextContent));
            Assert.Equal(loading ? ["Loading…"] : [],
                viewer.FindAll("[data-part=loading]").Select(progress => progress.GetAttribute("aria-label")));
        }
    }

    [Fact]
    public async Task Toolbar_ShouldKeepPosition_WhenOnlyPageFails()
    {
        var viewer = Render<TbPdfViewer>();
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 1)));

        var error = new PdfError(PdfErrorCode.Render, "Bad page", DocumentClosed: false);
        await viewer.InvokeAsync(() => Notifications.NotifyError(error));

        Assert.Equal(1, viewer.Tb().NumberField("Page").Value);
        Assert.Equal("of 5", viewer.Find(".tb-pdf-page-status").TextContent);
    }

    [Fact]
    public void TbPdfViewer_ShouldCloseDocument_WhenSourceBecomesNull()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf"));

        viewer.Render(parameters => parameters.Add(component => component.Source, (string?)null));

        Assert.Equal(["open", "close"], BridgeCalls);
    }

    [Fact]
    public async Task SetRotationAsync_ShouldThrowAndSendNothing_WhenGivenUndefinedEnumValue()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => controller.SetRotationAsync((PageRotation)45));

        Assert.Empty(Commands);
    }

    [Fact]
    public async Task SetPageRotationAsync_ShouldThrowAndSendNothing_WhenGivenUndefinedEnumValue()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => controller.SetPageRotationAsync(1, (PageRotation)45));

        Assert.Empty(Commands);
    }

    [Fact]
    public async Task SetPageRotationAsync_ShouldSendDegreesOrNull_WhenGivenRotationOrNull()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await controller.SetPageRotationAsync(2, PageRotation.Clockwise270);
        await controller.SetPageRotationAsync(2, null);

        Assert.Equal<object?>([270, null], Commands.Select(call => call.Arguments[1]));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void TbPdfViewer_ShouldSubscribeToRegions_WhenChangesAreHandledOrRegionsAreSet(bool handled, bool managed,
        bool expected)
    {
        Render<TbPdfViewer>(parameters =>
        {
            if (handled)
            {
                parameters.Add(component => component.OnRegionsChanged, (RegionsChangedArgs _) => { });
            }
            if (managed)
            {
                parameters.Add(component => component.Regions, Array.Empty<PdfRegion>());
            }
        });

        Assert.Equal(expected, Assert.IsType<ViewerSubscriptions>(AttachArgument(3)).Regions);
    }

    [Fact]
    public void TbPdfViewer_ShouldSubscribeOnlyToHandledNotifications_WhenAttaching()
    {
        Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnSelectionChanged, (SelectionChangedArgs _) => { }));

        Assert.Equal(new ViewerSubscriptions(false, Selection: true, false, false, false, Password: true), AttachArgument(3));
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisconnectBridge_WhenCalled()
    {
        var viewer = Render<TbPdfViewer>();

        await viewer.Instance.DisposeAsync();

        Assert.Equal("dispose", Assert.Single(Commands).Identifier);
    }

    [Fact]
    public async Task DisposeAsync_ShouldNotThrow_WhenCircuitIsGone()
    {
        var viewer = Render<TbPdfViewer>();
        _bridge.SetupVoid("dispose").SetException(new JSDisconnectedException("The circuit is gone."));

        await viewer.Instance.DisposeAsync();
    }
    [Fact]
    public void TbPdfViewer_ShouldExposeNoMethodsForJavaScript_WhenInspected()
    {
        var invokable = typeof(TbPdfViewer).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.GetCustomAttribute<JSInvokableAttribute>() is not null);

        Assert.Empty(invokable);
    }

    [Fact]
    public void DocumentLoadedNotification_ShouldReadPageCountAndPage_WhenDeserializedFromBridgeNotification()
    {
        var notification =
            System.Text.Json.JsonSerializer.Deserialize<DocumentLoadedNotification>("""{"pageCount":5,"page":2}""",
                InteropJson);

        Assert.Equal(new DocumentLoadedNotification(5, 2), notification);
    }

    [Fact]
    public void PdfRegionStyle_ShouldWriteNumberAndReadItBack_WhenBorderIsInPageUnits()
    {
        var style = new PdfRegionStyle
        {
            BorderWidth = PdfLength.PageUnits(1.5), BorderStyle = PdfBorderStyle.Dashed,
        };

        var json = System.Text.Json.JsonSerializer.Serialize(style, InteropJson);

        Assert.Equal("""{"borderWidth":1.5,"borderStyle":"dashed"}""", json);
        Assert.Equal(style, System.Text.Json.JsonSerializer.Deserialize<PdfRegionStyle>(json, InteropJson));
    }

    [Fact]
    public void PdfRegionStyle_ShouldWriteStringAndReadItBack_WhenBorderIsGivenAsCssLength()
    {
        var style = new PdfRegionStyle { BorderWidth = "4px" };

        var json = System.Text.Json.JsonSerializer.Serialize(style, InteropJson);

        Assert.Equal("""{"borderWidth":"4px"}""", json);
        Assert.Equal(style, System.Text.Json.JsonSerializer.Deserialize<PdfRegionStyle>(json, InteropJson));
    }

    [Fact]
    public void PdfViewerOptions_ShouldSerializeAsViewerReadsThem_WhenSent()
    {
        var options = new PdfViewerOptions
        {
            InitialZoom = PdfZoomMode.FitPage, KeepZoom = true, KeepRotation = true, CanvasBudget = 50_000_000,
            HideFormFields = true, KeyboardEditing = false, KeyboardStep = 0.5, KeyboardLargeStep = 25,
            KeyboardMoveModifier = PdfKeyModifier.Meta,
            KeyboardLargeStepModifier = PdfKeyModifier.Alt, SelectOnFocus = true, RoundCoordinates = true,
            SelectOnCreate = true, DrawOverRegions = true, ClickEditing = false, ClearSelectionOnOutsidePress = true,
            WheelZoom = false,
            Coordinates = PdfCoordinates.Display, RegionHitArea = PdfRegionHitArea.Border,
        };

        var json = System.Text.Json.JsonSerializer.Serialize(options, InteropJson);

        const string expected = """
            {"initialZoom":"fit-page","keepZoom":true,"keepRotation":true,"canvasBudget":50000000,"hideFormFields":true,
            "keyboardEditing":false,"keyboardStep":0.5,"keyboardLargeStep":25,"keyboardMoveModifier":"meta",
            "keyboardLargeStepModifier":"alt",
            "selectOnFocus":true,"roundCoordinates":true,
            "selectOnCreate":true,"drawOverRegions":true,"clickEditing":false,"clearSelectionOnOutsidePress":true,
            "wheelZoom":false,
            "coordinates":"display","regionHitArea":"border"}
            """;
        Assert.Equal(expected.Replace("\n", "").Replace("\r", ""), json);
    }

    [Theory]
    [InlineData(PdfLayout.Continuous, "\"continuous\"")]
    [InlineData(PdfLayout.SinglePage, "\"single-page\"")]
    public void PdfLayout_ShouldSerializeAsViewerReadsIt_WhenGivenEachLayout(PdfLayout layout, string expected)
    {
        Assert.Equal(expected, System.Text.Json.JsonSerializer.Serialize(layout, InteropJson));
    }

    [Fact]
    public void Options_ShouldGoWithAttach_WhenFirstRendered()
    {
        var options = new PdfViewerOptions { KeyboardEditing = false };

        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Options, options));

        Assert.Equal(options, AttachArgument(2));
    }

    [Fact]
    public void Options_ShouldBeAppliedThroughConfigure_WhenChangedAfterFirstRender()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Options, new()));
        var changed = new PdfViewerOptions { RoundCoordinates = true };

        viewer.Render(parameters => parameters.Add(component => component.Options, changed));

        var call = Assert.Single(Commands);
        Assert.Equal("configure", call.Identifier);
        Assert.Equal(changed, call.Arguments[0]);
    }

    [Fact]
    public void Options_ShouldSendNothing_WhenEqualRecordIsSetAgain()
    {
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.Options, new PdfViewerOptions { WheelZoom = false }));
        var sent = _bridge.Invocations.Count;

        viewer.Render(parameters =>
            parameters.Add(component => component.Options, new PdfViewerOptions { WheelZoom = false }));

        Assert.Equal(sent, _bridge.Invocations.Count);
    }

    [Fact]
    public async Task Subscriptions_ShouldBeSentAgainAndReachHandler_WhenHandlerIsSetAfterFirstRender()
    {
        RegionsChangedArgs? received = null;
        var viewer = Render<TbPdfViewer>();

        viewer.Render(parameters => parameters.Add(component => component.OnRegionsChanged, args => received = args));
        var drawn = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));
        var changes = new ChangesNotification(1, new RegionChanges([drawn], [], []), null);
        await viewer.InvokeAsync(() => Notifications.NotifyChanges(changes));

        var call = Assert.Single(Commands);
        Assert.Equal("subscribe", call.Identifier);
        Assert.Equal(new ViewerSubscriptions(Regions: true, false, false, false, false, Password: true), call.Arguments[0]);
        Assert.Equal([drawn], received!.Added);
    }

    [Fact]
    public async Task Controller_ShouldRunWaitingCommandsInOrderAfterOpening_WhenIssuedBeforeViewerAttaches()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var controller = new PdfViewerController();
        var tool = controller.SetToolAsync(PdfTool.DrawRectangle);
        var zoom = controller.SetZoomAsync(2);

        Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, controller)
            .Add(component => component.Source, "/a.pdf"));
        await Task.WhenAll(tool, zoom);

        Assert.Equal(["open", "setTool", "setZoom"], bridge.Calls);
    }

    [Fact]
    public async Task Controller_ShouldCancelWaitingCommand_WhenTokenIsCanceledBeforeViewerAttaches()
    {
        var controller = new PdfViewerController();
        using var cancellation = new CancellationTokenSource();
        var turn = controller.GoToPageAsync(2, cancellation.Token);

        await cancellation.CancelAsync();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => turn);
        Assert.Empty(Commands);
    }

    [Fact]
    public async Task GoToPageAsync_ShouldCompleteOnlyOnceBrowserHasShownPage_WhenCalled()
    {
        var shown = _bridge.SetupVoid("goToPage", 4);
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var turn = controller.GoToPageAsync(4, Xunit.TestContext.Current.CancellationToken);
        Assert.False(turn.IsCompleted);
        shown.SetVoidResult();

        await turn;
    }

    [Fact]
    public async Task Controller_ShouldTrackStateFromNotifications_WhenViewerReports()
    {
        var controller = new PdfViewerController();
        var changes = 0;
        controller.StateChanged += () => changes++;
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 2)));
        var loaded = (controller.IsDocumentOpen, controller.PageCount, controller.CurrentPage);
        await viewer.InvokeAsync(() => Notifications.NotifyPageChanged(new PageChangedArgs(4)));

        Assert.Equal((true, 5, 2), loaded);
        Assert.Equal((true, 5, 4), (controller.IsDocumentOpen, controller.PageCount, controller.CurrentPage));
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Controller_ShouldReportNoDocument_WhenNewSourceIsOpening()
    {
        var controller = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, controller)
            .Add(component => component.Source, "/a.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 2)));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));

        Assert.Equal((false, 0, 0), (controller.IsDocumentOpen, controller.PageCount, controller.CurrentPage));
    }

    [Fact]
    public async Task Controller_ShouldMoveStateToNewController_WhenParameterChanges()
    {
        var first = new PdfViewerController();
        var second = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, first));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(5, 2)));

        viewer.Render(parameters => parameters.Add(component => component.Controller, second));
        await second.SetZoomAsync(2);
        var waiting = first.SetZoomAsync(3);

        Assert.Equal((5, 2), (second.PageCount, second.CurrentPage));
        Assert.Equal((0, 0), (first.PageCount, first.CurrentPage));
        Assert.Equal(["setZoom"], BridgeCalls);
        Assert.False(waiting.IsCompleted);
    }

    [Fact]
    public void Controller_ShouldRefuseSecondViewer_WhenOneAlreadyHasIt()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        var refusal = Record.Exception(() =>
            Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller)));

        Assert.IsType<InvalidOperationException>(refusal?.InnerException ?? refusal);
    }

    [Fact]
    public async Task Controller_ShouldWaitForNextViewer_WhenItsViewerIsDisposed()
    {
        var controller = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));
        await viewer.Instance.DisposeAsync();

        var zoom = controller.SetZoomAsync(2);

        Assert.Equal(["dispose"], BridgeCalls);
        Assert.False(zoom.IsCompleted);
    }

    [Fact]
    public async Task Controller_ShouldOpenNewSourceBeforeRunningWaitingCommands_WhenControllerAndSourceChangeTogether()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var first = new PdfViewerController();
        var second = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, first)
            .Add(component => component.Source, "/a.pdf"));
        var queued = second.SetToolAsync(PdfTool.DrawRectangle);

        viewer.Render(parameters => parameters
            .Add(component => component.Controller, second)
            .Add(component => component.Source, "/b.pdf"));
        await queued;

        Assert.Equal(["open", "open", "setTool"], bridge.Calls);
    }

    [Fact]
    public async Task Controller_ShouldNotTakeOver_WhenReplacedAgainBeforeItsSourceOpened()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var first = new PdfViewerController();
        var second = new PdfViewerController();
        var third = new PdfViewerController();
        // The toolbar's own fields would call this stand-in bridge too.
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Controller, first)
            .Add(component => component.Source, "/a.pdf").Add(component => component.ShowToolbar, false));
        await viewer.InvokeAsync(() => viewer.Instance.HandleDocumentLoadedAsync(new DocumentLoadedNotification(5, 2)));
        var answered = new TaskCompletionSource();
        bridge.Held = ("open", answered.Task);
        var queued = second.SetToolAsync(PdfTool.DrawRectangle);

        viewer.Render(parameters => parameters
            .Add(component => component.Controller, second)
            .Add(component => component.Source, "/b.pdf"));
        viewer.Render(parameters => parameters
            .Add(component => component.Controller, third)
            .Add(component => component.Source, "/c.pdf"));
        await viewer.InvokeAsync(answered.SetResult);
        await third.SetZoomAsync(2);

        Assert.Equal(["open", "open", "open", "setZoom"], bridge.Calls);
        Assert.False(queued.IsCompleted);
    }

    [Fact]
    public async Task Controller_ShouldGiveUpCopiedState_WhenReplacedAgainWhileOptionsWereBeingSent()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var first = new PdfViewerController();
        var second = new PdfViewerController();
        var third = new PdfViewerController();
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, first));
        await viewer.InvokeAsync(() => viewer.Instance.HandleDocumentLoadedAsync(new DocumentLoadedNotification(5, 2)));
        await viewer.InvokeAsync(() => viewer.Instance.HandlePageColorsChangedAsync(true));
        await viewer.InvokeAsync(() => viewer.Instance.HandleFullScreenChangedAsync(true));
        var answered = new TaskCompletionSource();
        bridge.Held = ("configure", answered.Task);

        viewer.Render(parameters => parameters
            .Add(component => component.Controller, second)
            .Add(component => component.Options, new PdfViewerOptions { WheelZoom = false }));
        viewer.Render(parameters => parameters.Add(component => component.Controller, third));
        await viewer.InvokeAsync(answered.SetResult);

        Assert.Equal((false, 0, 0), (second.IsDocumentOpen, second.PageCount, second.CurrentPage));
        Assert.Equal((5, 2), (third.PageCount, third.CurrentPage));
        Assert.Equal((false, true), (second.PagesAreDark, third.PagesAreDark));
        Assert.Equal((false, true), (second.IsFullScreen, third.IsFullScreen));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Controller_ShouldNotKeepDarkPages_WhenItLosesTheViewerBeforeTheFirstDocumentWasSent(bool disposed)
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var (first, second) = (new PdfViewerController(), new PdfViewerController());
        var answered = new TaskCompletionSource();
        bridge.Held = ("open", answered.Task);
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Source, "/a.pdf")
            .Add(component => component.Controller, first).Add(component => component.PageColors, PdfPageColors.Dark));
        await viewer.InvokeAsync(() => viewer.Instance.HandlePageColorsChangedAsync(true));

        if (disposed)
        {
            await viewer.Instance.DisposeAsync();
        }
        else
        {
            viewer.Render(parameters => parameters.Add(component => component.Controller, second));
        }
        await viewer.InvokeAsync(answered.SetResult);

        Assert.Equal((false, !disposed), (first.PagesAreDark, second.PagesAreDark));
    }

    [Fact]
    public async Task Viewer_ShouldAttachOnceItsScriptArrives_WhenTheBrowserCouldntLoadItAtFirst()
    {
        var (time, logs, bridge) = (new FakeTimeProvider(), new FakeLogCollector(), new RecordingBridge());
        Services.AddSingleton<TimeProvider>(time);
        Services.AddSingleton<ILogger<TbPdfViewer>>(new FakeLogger<TbPdfViewer>(logs));
        var script = new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)) { FailedImports = 2 };
        Services.AddSingleton<IJSRuntime>(script);
        var controller = new PdfViewerController();
        var cut = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        // On the renderer's own thread, the viewer goes on to its next wait before the clock moves again.
        await cut.InvokeAsync(() => time.Advance(TimeSpan.FromSeconds(1)));
        await cut.InvokeAsync(() => time.Advance(TimeSpan.FromSeconds(2)));
        await controller.SetZoomAsync(2);

        Assert.Equal(["setZoom"], bridge.Calls);
        Assert.Equal(["", "?retry=1", "?retry=2"], script.Imports.Select(address => address.Split(".js")[1]));
        Assert.Equal(49902, Assert.Single(logs.GetSnapshot()).Id.Id);
    }

    [Fact]
    public async Task Controller_ShouldStayFreeForAnotherViewer_WhenViewerIsDisposedWhileAttaching()
    {
        var attach = new TaskCompletionSource<IJSObjectReference>();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(attach.Task));
        var bridge = new RecordingBridge();
        var controller = new PdfViewerController();
        var first = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await first.Instance.DisposeAsync();
        await first.InvokeAsync(() => attach.SetResult(bridge));
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));
        await controller.SetZoomAsync(2);

        Assert.Equal(["dispose", "setZoom"], bridge.Calls);
    }
    [Fact]
    public void Regions_ShouldAllGoInOneCallAfterOpening_WhenFirstRendered()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));

        Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.Regions, ManyRegions(3)));

        Assert.Equal(["open", "applyRegions"], bridge.Calls);
        var batch = Assert.IsType<RegionBatch>(bridge.Arguments[1][0]);
        Assert.Equal(3, batch.Upsert.Count);
        Assert.Empty(batch.Remove);
    }

    [Fact]
    public void Regions_ShouldSendOnlyRegionThatChanged_WhenOneOfAThousandChanges()
    {
        var regions = ManyRegions(1_000);
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, regions));
        var changed = regions.ToArray();
        changed[500] = changed[500] with { Locked = true };

        viewer.Render(parameters => parameters.Add(component => component.Regions, changed));

        var batches = SentBatches.ToList();
        Assert.Equal(2, batches.Count);
        Assert.Equal([changed[500]], batches[1].Upsert);
        Assert.Empty(batches[1].Remove);
    }

    [Fact]
    public void Regions_ShouldSendIdsToRemove_WhenRegionsLeaveList()
    {
        var regions = ManyRegions(3);
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, regions));

        viewer.Render(parameters => parameters.Add(component => component.Regions, regions[..1]));

        var batch = SentBatches.Last();
        Assert.Empty(batch.Upsert);
        Assert.Equal(["region-1", "region-2"], batch.Remove);
    }

    [Fact]
    public void Regions_ShouldSendNothing_WhenListIsSetAgainWithEqualRegions()
    {
        PdfRegion[] Tagged() =>
        [
            new("a", 1, new PageRect(1, 2, 3, 4)) { AppData = new Dictionary<string, string> { ["k"] = "v" } },
        ];
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, Tagged()));

        viewer.Render(parameters => parameters.Add(component => component.Regions, Tagged()));

        Assert.Single(SentBatches);
    }

    [Fact]
    public async Task Regions_ShouldSendNothing_WhenPageChangesAndRegionsAreOnEveryPage()
    {
        var regions = ManyRegions(3);
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.Regions, regions));

        await viewer.InvokeAsync(() => Notifications.NotifyPageChanged(new PageChangedArgs(2)));
        viewer.Render(parameters => parameters.Add(component => component.Regions, regions));

        Assert.Single(SentBatches);
    }

    [Fact]
    public async Task Regions_ShouldSendNothing_WhenApplicationWritesUserMoveIntoItsList()
    {
        var list = new List<PdfRegion>(ManyRegions(3));
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Regions, list)
            .Add(component => component.OnRegionsChanged, (RegionsChangedArgs args) =>
            {
                foreach (var update in args.Updated)
                {
                    list[list.FindIndex(region => region.Id == update.Region.Id)] = update.Region;
                }
            }));
        var moved = list[1] with { Rect = new PageRect(50, 50, 10, 10) };
        var notification = UserMoved(9, list[1], moved);

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(notification));
        viewer.Render(parameters => parameters.Add(component => component.Regions, list));

        Assert.Equal(moved, list[1]);
        Assert.Single(SentBatches);
    }

    [Fact]
    public async Task Regions_ShouldSendListValueBasedOnUserMove_WhenApplicationKeepsItsOwnValue()
    {
        var regions = ManyRegions(2);
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, regions));
        var notification = UserMoved(9, regions[1], regions[1] with { Rect = new PageRect(50, 50, 10, 10) });

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(notification));
        viewer.Render(parameters => parameters.Add(component => component.Regions, regions));

        var undo = SentBatches.Last();
        Assert.Equal([regions[1]], undo.Upsert);
        Assert.Equal(9, undo.BasedOn);
    }

    [Fact]
    public async Task Regions_ShouldRemoveDrawnRegion_WhenApplicationDoesNotAddItToItsList()
    {
        var regions = ManyRegions(1);
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, regions));
        var drawn = new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4));
        var notification = new ChangesNotification(5, new RegionChanges([drawn], [], []), null);

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(notification));
        viewer.Render(parameters => parameters.Add(component => component.Regions, regions));

        var batch = SentBatches.Last();
        Assert.Empty(batch.Upsert);
        Assert.Equal(["drawn"], batch.Remove);
    }

    [Fact]
    public void Regions_ShouldBeSentAgainAfterOpening_WhenSourceChanges()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var regions = ManyRegions(2);
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.Regions, regions));

        viewer.Render(parameters => parameters
            .Add(component => component.Source, "/b.pdf")
            .Add(component => component.Regions, regions));

        Assert.Equal(["open", "applyRegions", "open", "applyRegions"], bridge.Calls);
        Assert.Equal(2, Assert.IsType<RegionBatch>(bridge.Arguments[3][0]).Upsert.Count);
    }

    [Fact]
    public void Regions_ShouldThrow_WhenTwoRegionsShareId()
    {
        var twin = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));

        var error = Record.Exception(() =>
            Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, [twin, twin])));

        Assert.IsType<InvalidOperationException>(error?.InnerException ?? error);
    }

    [Fact]
    public async Task Regions_ShouldLeaveBrowserRegionsAlone_WhenNull()
    {
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnRegionsChanged, (RegionsChangedArgs _) => { }));
        var drawn = new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4));
        var notification = new ChangesNotification(5, new RegionChanges([drawn], [], []), null);

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(notification));
        viewer.Render();

        Assert.Empty(SentBatches);
    }

    [Fact]
    public void RegionBatch_ShouldSerializeAsViewerReadsIt_WhenSent()
    {
        var batch = new RegionBatch([new PdfRegion("a", null, new PageRect(1, 2, 3, 4))], ["b"], 7);

        using var json = System.Text.Json.JsonSerializer.SerializeToDocument(batch, InteropJson);

        var root = json.RootElement;
        Assert.Equal(System.Text.Json.JsonValueKind.Null, root.GetProperty("upsert")[0].GetProperty("page").ValueKind);
        Assert.Equal("b", root.GetProperty("remove")[0].GetString());
        Assert.Equal(7, root.GetProperty("basedOn").GetInt64());
    }

    [Fact]
    public void PdfRegion_ShouldEqualAnother_WhenAppDataHasSameEntriesInAnotherDictionary()
    {
        var first = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4))
        {
            AppData = new Dictionary<string, string> { ["section"] = "3", ["step"] = "1" },
        };
        var reordered = new SortedDictionary<string, string> { ["step"] = "1", ["section"] = "3" };
        var second = first with { AppData = reordered };

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void PdfRegion_ShouldEqualAnother_WhenGuidesHaveSameItemsInAnotherList()
    {
        var first = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4))
        {
            Guides = [new(PdfGuideAxis.Vertical, 0.25), new(PdfGuideAxis.Horizontal, 0.5)],
        };
        var second = first with
        {
            Guides = new List<PdfGuide> { new(PdfGuideAxis.Vertical, 0.25), new(PdfGuideAxis.Horizontal, 0.5) },
        };

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void PdfRegion_ShouldDifferFromAnother_WhenGuidesDifferInOrderOrStyle()
    {
        PdfGuide column = new(PdfGuideAxis.Vertical, 0.25), row = new(PdfGuideAxis.Horizontal, 0.5);
        var first = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4)) { Guides = [column, row] };

        Assert.NotEqual(first, first with { Guides = [row, column] });
        Assert.NotEqual(first, first with { Guides = [column, row with { LineStyle = PdfBorderStyle.Dotted }] });
        Assert.NotEqual(first, first with { Guides = [] });
    }

    [Fact]
    public void PdfRegion_ShouldDifferFromAnother_WhenAnyOnePropertyDiffers()
    {
        var original = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));
        // A property added to the record has to be added here, and to its Equals, or this fails.
        var other = new Dictionary<string, object?>
        {
            [nameof(PdfRegion.Id)] = "b",
            [nameof(PdfRegion.Page)] = 2,
            [nameof(PdfRegion.Rect)] = new PageRect(9, 9, 9, 9),
            [nameof(PdfRegion.Locked)] = true,
            [nameof(PdfRegion.Selectable)] = false,
            [nameof(PdfRegion.Hidden)] = true,
            [nameof(PdfRegion.Decorative)] = true,
            [nameof(PdfRegion.EditableWhenReadOnly)] = true,
            [nameof(PdfRegion.FocusOrder)] = 3,
            [nameof(PdfRegion.Label)] = "other",
            [nameof(PdfRegion.Kind)] = "other",
            [nameof(PdfRegion.CssClass)] = "other",
            [nameof(PdfRegion.AppData)] = new Dictionary<string, string> { ["k"] = "v" },
            [nameof(PdfRegion.Style)] = new PdfRegionStyle { Color = "red" },
            [nameof(PdfRegion.Shape)] = PdfRegionShape.Line,
            [nameof(PdfRegion.Guides)] = new[] { new PdfGuide(PdfGuideAxis.Vertical, 0.5) },
        };
        var properties = typeof(PdfRegion).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        Assert.Equal(other.Keys.Order(), properties.Select(property => property.Name).Order());
        foreach (var property in properties)
        {
            var copy = original with { };
            property.SetValue(copy, other[property.Name]);
            Assert.NotEqual(original, copy);
        }
    }

    [Fact]
    public async Task OnSelectionChanged_ShouldNotWaitForRegionsHandler_WhenBothArriveTogether()
    {
        var waiting = new TaskCompletionSource();
        SelectionChangedArgs? selection = null;
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.OnRegionsChanged, (RegionsChangedArgs _) => waiting.Task)
            .Add(component => component.OnSelectionChanged, args => selection = args));
        var drawn = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));
        var changes = new ChangesNotification(3, new RegionChanges([drawn], [], []), new(ChangeOrigin.User, "a", 1));

        var handled = viewer.InvokeAsync(() => Notifications.NotifyChanges(changes));
        var raisedWhileWaiting = selection;
        waiting.SetResult();
        await handled;

        Assert.Equal(new SelectionChangedArgs(3, ChangeOrigin.User, "a", 1), raisedWhileWaiting);
    }

    [Fact]
    public async Task OnSelectionChanged_ShouldStillBeRaised_WhenRegionsHandlerThrows()
    {
        SelectionChangedArgs? selection = null;
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.OnRegionsChanged, (RegionsChangedArgs _) => throw new FormatException())
            .Add(component => component.OnSelectionChanged, args => selection = args));
        var drawn = new PdfRegion("a", 1, new PageRect(1, 2, 3, 4));
        var changes = new ChangesNotification(3, new RegionChanges([drawn], [], []), new(ChangeOrigin.User, "a", 1));

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(changes));

        Assert.NotNull(selection);
        Assert.IsType<FormatException>(await Renderer.UnhandledException);
    }

    [Fact]
    public async Task OnRegionsChanged_ShouldIgnoreChangesFromPreviousDocument_WhenSourceHasChanged()
    {
        var received = new List<RegionsChangedArgs>();
        var regions = ManyRegions(1);
        var moved = regions[0] with { Rect = new PageRect(50, 50, 10, 10) };
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.Regions, regions)
            .Add(component => component.OnRegionsChanged, received.Add));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifyChanges(UserMoved(9, regions[0], moved)));
        viewer.Render(parameters => parameters.Add(component => component.Regions, regions));
        var whileOpening = (received.Count, SentBatches.Count());
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));
        await viewer.InvokeAsync(() => Notifications.NotifyChanges(UserMoved(12, regions[0], moved)));

        // One batch per document, and none to undo the late change, which was never taken as known.
        Assert.Equal((0, 2), whileOpening);
        Assert.Single(received);
    }

    [Fact]
    public void TbPdfViewer_ShouldSubscribeToDrawnRegions_WhenOnRegionDrawnHasHandler()
    {
        Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnRegionDrawn, (RegionDrawnArgs _) => { }));

        Assert.Equal(new ViewerSubscriptions(false, false, Drawn: true, false, false, Password: true), AttachArgument(3));
    }

    [Fact]
    public void RegionDrawnNotification_ShouldReadDrawnRegion_WhenDeserializedFromBridge()
    {
        const string json = """
            {"region":{"id":"d","page":2,"rect":{"x":1,"y":2,"width":3,"height":4},"shape":"rect","kind":"heading",
                       "locked":false,"selectable":true,"hidden":false}}
            """;

        var notification = System.Text.Json.JsonSerializer.Deserialize<RegionDrawnNotification>(json, InteropJson)!;

        Assert.Equal(new PdfRegion("d", 2, new PageRect(1, 2, 3, 4)) { Kind = "heading" }, notification.Region);
    }

    [Fact]
    public async Task OnRegionDrawn_ShouldReceiveDrawnRegion_WhenBridgeNotifies()
    {
        RegionDrawnArgs? received = null;
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnRegionDrawn, args => received = args));
        var drawn = new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4)) { Kind = "heading" };

        await viewer.InvokeAsync(() => Notifications.NotifyRegionDrawn(new RegionDrawnNotification(drawn)));

        Assert.Equal(drawn, received!.Region);
    }

    [Fact]
    public async Task NotifyRegionDrawn_ShouldCompleteOnlyOnceHandlerHasFinished_WhenHandlerWaits()
    {
        var waiting = new TaskCompletionSource();
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnRegionDrawn, (RegionDrawnArgs _) => waiting.Task));
        var drawn = new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4));

        // The notification's own task, which the browser keeps the draft for as long as it's unanswered.
        var notified = await viewer.InvokeAsync(() => Task.FromResult(
            Notifications.NotifyRegionDrawn(new RegionDrawnNotification(drawn))));
        // Whatever the notification had queued has run by the time this returns.
        await viewer.InvokeAsync(() => { });
        var answeredWhileWaiting = notified.IsCompleted;
        waiting.SetResult();
        await notified;

        Assert.False(answeredWhileWaiting);
    }

    [Fact]
    public async Task Regions_ShouldSendDrawnRegionBeforeNotificationCompletes_WhenButtonClickLetsHandlerKeepIt()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var page = Render<DrawingPage>();
        var viewer = page.FindComponent<TbPdfViewer>().Instance;
        var drawn = new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4));

        // The notification's own task, which is what the browser waits on. The dispatcher's task completes later.
        var notified = await page.InvokeAsync(() => Task.FromResult(
            viewer.HandleRegionDrawnAsync(new RegionDrawnNotification(drawn))));
        // The browser discards the draft when the notification completes, so the region must be on its way by then.
        var sentByThen = notified.ContinueWith(_ => bridge.Calls.Contains("applyRegions"),
            TaskContinuationOptions.ExecuteSynchronously);
        var sentWhileWaiting = bridge.Calls.Contains("applyRegions");
        await page.Find("button").ClickAsync(new());

        Assert.False(sentWhileWaiting);
        Assert.True(await sentByThen);
        Assert.Equal([drawn], Assert.IsType<RegionBatch>(bridge.Arguments[^1][0]).Upsert);
    }

    [Fact]
    public async Task Regions_ShouldSendDrawnRegionBeforeNotificationCompletes_WhenSameRenderSendsOptionsFirst()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var page = Render<DrawingPage>(parameters => parameters.Add(component => component.ChangeOptionsOnKeep, true));
        var viewer = page.FindComponent<TbPdfViewer>().Instance;
        var drawn = new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4));
        var optionsAnswered = new TaskCompletionSource();
        bridge.Held = ("configure", optionsAnswered.Task);

        var notified = await page.InvokeAsync(() => Task.FromResult(
            viewer.HandleRegionDrawnAsync(new RegionDrawnNotification(drawn))));
        var sentByThen = notified.ContinueWith(_ => bridge.Calls.Contains("applyRegions"),
            TaskContinuationOptions.ExecuteSynchronously);
        await page.Find("button").ClickAsync(new());
        // Whatever the notification had queued has run by the time this returns.
        await page.InvokeAsync(() => { });
        var answeredBeforeRegionsWereSent = notified.IsCompleted;
        await page.InvokeAsync(optionsAnswered.SetResult);

        Assert.False(answeredBeforeRegionsWereSent);
        Assert.True(await sentByThen);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnRegionDrawn_ShouldCancelToken_WhenDraftIsDiscardedWhileHandlerWaits(bool byDisposal)
    {
        var waiting = new TaskCompletionSource();
        var token = CancellationToken.None;
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.OnRegionDrawn, (RegionDrawnArgs args) =>
            {
                token = args.CancellationToken;
                return waiting.Task;
            }));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));
        var drawn = new RegionDrawnNotification(new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4)));
        var notified = viewer.InvokeAsync(() => Notifications.NotifyRegionDrawn(drawn));
        var canceledWhileDraftWasThere = token.IsCancellationRequested;

        if (byDisposal)
        {
            await viewer.Instance.DisposeAsync();
        }
        else
        {
            viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        }
        var canceledOnceDraftWasDiscarded = token.IsCancellationRequested;
        waiting.SetResult();
        await notified;

        Assert.Equal((false, true), (canceledWhileDraftWasThere, canceledOnceDraftWasDiscarded));
    }

    [Fact]
    public async Task OnRegionDrawn_ShouldNotBeRaised_WhenDrawIsReportedAfterViewerIsDisposed()
    {
        var received = new List<RegionDrawnArgs>();
        var viewer =
            Render<TbPdfViewer>(parameters => parameters.Add(component => component.OnRegionDrawn, received.Add));
        var drawn = new RegionDrawnNotification(new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4)));
        var notifications = Notifications;
        await viewer.Instance.DisposeAsync();

        await viewer.InvokeAsync(() => notifications.NotifyRegionDrawn(drawn));

        Assert.Empty(received);
    }

    [Fact]
    public async Task DisposeAsync_ShouldNotThrow_WhenCalledTwice()
    {
        var viewer = Render<TbPdfViewer>();

        await viewer.Instance.DisposeAsync();
        await viewer.Instance.DisposeAsync();
    }

    [Fact]
    public async Task OnRegionDrawn_ShouldGiveTokenThatIsNotCanceled_WhenDrawnOnDocumentOpenedAfterAnother()
    {
        var received = new List<RegionDrawnArgs>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.OnRegionDrawn, received.Add));
        var drawn = new RegionDrawnNotification(new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4)));
        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));

        await viewer.InvokeAsync(() => Notifications.NotifyRegionDrawn(drawn));

        Assert.False(Assert.Single(received).CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task OnRegionDrawn_ShouldIgnoreDraftFromPreviousDocument_WhenSourceHasChanged()
    {
        var received = new List<RegionDrawnArgs>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.OnRegionDrawn, received.Add));
        var drawn = new RegionDrawnNotification(new PdfRegion("drawn", 1, new PageRect(1, 2, 3, 4)));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifyRegionDrawn(drawn));
        var whileOpening = received.Count;
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));
        await viewer.InvokeAsync(() => Notifications.NotifyRegionDrawn(drawn));

        Assert.Equal(0, whileOpening);
        Assert.Single(received);
    }

    [Fact]
    public async Task CommitDraftAsync_ShouldSendDraftId_WhenCalled()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await controller.CommitDraftAsync("drawn");

        var call = Assert.Single(Commands);
        Assert.Equal(("commitDraft", "drawn"), (call.Identifier, call.Arguments[0]));
    }

    [Fact]
    public async Task DiscardDraftAsync_ShouldSendDraftId_WhenCalled()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await controller.DiscardDraftAsync("drawn");

        var call = Assert.Single(Commands);
        Assert.Equal(("discardDraft", "drawn"), (call.Identifier, call.Arguments[0]));
    }

    [Fact]
    public void ReadOnly_ShouldBeSentAfterAttaching_WhenTrueOnFirstRender()
    {
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.ReadOnly, true));

        var call = Assert.Single(Commands);
        Assert.Equal(("setReadOnly", true), (call.Identifier, call.Arguments[0]));
    }

    [Fact]
    public void ReadOnly_ShouldSendOnlyChanges_WhenRenderedAgain()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.ReadOnly, true));

        viewer.Render(parameters => parameters.Add(component => component.ReadOnly, true));
        viewer.Render(parameters => parameters.Add(component => component.ReadOnly, false));

        Assert.Equal([true, false], Commands.Select(call => call.Arguments[0]));
        Assert.All(BridgeCalls, call => Assert.Equal("setReadOnly", call));
    }

    [Fact]
    public void TbPdfViewer_ShouldSubscribeToDeleteRequests_WhenOnDeleteRequestedHasHandler()
    {
        Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnDeleteRequested, (DeleteRequestedArgs _) => { }));

        var expected = new ViewerSubscriptions(Regions: false, Selection: false, Drawn: false, DeleteRequested: true,
            WheelZoom: false, Password: true);
        Assert.Equal(expected, AttachArgument(3));
    }

    [Fact]
    public void DeleteRequestedArgs_ShouldReadRegion_WhenDeserializedFromBridge()
    {
        const string json = """
            {"region":{"id":"a","page":2,"rect":{"x":1,"y":2,"width":3,"height":4},"shape":"rect","locked":false,
                       "selectable":true,"hidden":false}}
            """;

        var args = System.Text.Json.JsonSerializer.Deserialize<DeleteRequestedArgs>(json, InteropJson)!;

        Assert.Equal(new PdfRegion("a", 2, new PageRect(1, 2, 3, 4)), args.Region);
    }

    [Fact]
    public async Task OnDeleteRequested_ShouldReceiveRegion_WhenBridgeNotifies()
    {
        DeleteRequestedArgs? received = null;
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnDeleteRequested, args => received = args));
        var requested = new DeleteRequestedArgs(new PdfRegion("a", 1, new PageRect(1, 2, 3, 4)));

        await viewer.InvokeAsync(() => Notifications.NotifyDeleteRequested(requested));

        Assert.Equal(requested, received);
    }

    [Fact]
    public async Task OnDeleteRequested_ShouldIgnoreRequestFromPreviousDocument_WhenSourceHasChanged()
    {
        var received = new List<DeleteRequestedArgs>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.OnDeleteRequested, received.Add));
        var requested = new DeleteRequestedArgs(new PdfRegion("a", 1, new PageRect(1, 2, 3, 4)));
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));

        viewer.Render(parameters => parameters.Add(component => component.Source, "/b.pdf"));
        await viewer.InvokeAsync(() => Notifications.NotifyDeleteRequested(requested));
        var whileOpening = received.Count;
        await viewer.InvokeAsync(() => Notifications.NotifyDocumentLoaded(new DocumentLoadedNotification(3, 1)));
        await viewer.InvokeAsync(() => Notifications.NotifyDeleteRequested(requested));

        Assert.Equal(0, whileOpening);
        Assert.Single(received);
    }

    [Fact]
    public async Task OnDeleteRequested_ShouldNotBeRaised_WhenRequestArrivesAfterViewerIsDisposed()
    {
        var received = new List<DeleteRequestedArgs>();
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.OnDeleteRequested, received.Add));
        var requested = new DeleteRequestedArgs(new PdfRegion("a", 1, new PageRect(1, 2, 3, 4)));
        var notifications = Notifications;
        await viewer.Instance.DisposeAsync();

        await viewer.InvokeAsync(() => notifications.NotifyDeleteRequested(requested));

        Assert.Empty(received);
    }

    [Fact]
    public async Task MoveRegionByAsync_ShouldSendIdAndDistance_WhenCalled()
    {
        var controller = new PdfViewerController();
        Render<TbPdfViewer>(parameters => parameters.Add(component => component.Controller, controller));

        await controller.MoveRegionByAsync("a", 10, -2.5);

        var call = Assert.Single(Commands);
        Assert.Equal("moveRegionBy", call.Identifier);
        Assert.Equal(["a", 10d, -2.5], call.Arguments);
    }

    /// <summary>Every region the browser was asked to select through the selection parameter, in order.</summary>
    private IEnumerable<object?> SentSelections => _bridge.Invocations
        .Where(call => call.Identifier == "selectRegionIfPresent")
        .Select(call => call.Arguments[0]);

    private static ChangesNotification UserSelected(long sequence, string? id) =>
        new(sequence, null, new SelectionState(ChangeOrigin.User, id, id is null ? 0 : 1));

    /// <summary>What the browser reports when one of the viewer's own commands leaves nothing selected.</summary>
    private static readonly ChangesNotification NothingSelected =
        new(1, null, new SelectionState(ChangeOrigin.Api, null, 0));

    [Fact]
    public void SelectedRegionId_ShouldBeSentAfterRegions_WhenOneRenderAddsAndSelectsRegion()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, ManyRegions(0)));

        viewer.Render(parameters => parameters
            .Add(component => component.Regions, ManyRegions(1))
            .Add(component => component.SelectedRegionId, "region-0"));

        Assert.Equal(["applyRegions", "selectRegionIfPresent"], bridge.Calls);
        Assert.Equal(["region-0"], bridge.Arguments[1]);
    }

    [Fact]
    public async Task SelectedRegionId_ShouldNotBeSentAgain_WhenUserSelectsAnotherRegionAndValueStays()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionId, "a")
            .Add(component => component.OnSelectionChanged, (SelectionChangedArgs _) => { }));
        await viewer.InvokeAsync(() => Notifications.NotifyChanges(UserSelected(1, "b")));

        viewer.Render(parameters => parameters.Add(component => component.SelectedRegionId, "a"));

        Assert.Equal(["a"], SentSelections);
    }

    [Fact]
    public void SelectedRegionId_ShouldSendNull_WhenClearedAfterSelecting()
    {
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.SelectedRegionId, "a"));

        viewer.Render(parameters => parameters.Add(component => component.SelectedRegionId, (string?)null));

        Assert.Equal(["a", null], SentSelections);
    }

    [Fact]
    public async Task SelectedRegionId_ShouldNotBeSentBack_WhenItFollowsUsersSelection()
    {
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.SelectedRegionIdChanged, (string? _) => { }));
        await viewer.InvokeAsync(() => Notifications.NotifyChanges(UserSelected(1, "a")));

        viewer.Render(parameters => parameters.Add(component => component.SelectedRegionId, "a"));

        Assert.Empty(SentSelections);
    }

    [Fact]
    public void SelectedRegionId_ShouldBeSentAgainAfterRegions_WhenSourceChanges()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var regions = ManyRegions(1);
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.Source, "/a.pdf")
            .Add(component => component.Regions, regions)
            .Add(component => component.SelectedRegionId, "region-0"));

        viewer.Render(parameters => parameters
            .Add(component => component.Source, "/b.pdf")
            .Add(component => component.Regions, regions)
            .Add(component => component.SelectedRegionId, "region-0"));

        string[] forOneDocument = ["open", "applyRegions", "selectRegionIfPresent"];
        Assert.Equal([.. forOneDocument, .. forOneDocument], bridge.Calls);
    }

    [Fact]
    public async Task SelectedRegionId_ShouldStillBeSent_WhenRemovingSelectedRegionClearsBoundValueFirst()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var page = Render<SelectingPage>();
        var viewer = page.FindComponent<TbPdfViewer>().Instance;
        var answered = new TaskCompletionSource();
        bridge.Held = ("applyRegions", answered.Task);

        await page.InvokeAsync(() =>
        {
            page.Instance.Regions.RemoveAt(0);
            page.Instance.SelectedId = "region-1";
            page.Instance.Refresh();
        });
        // The browser deselects the removed region, and reports that before it answers the call that removed it.
        await page.InvokeAsync(() => viewer.HandleChangesAsync(NothingSelected));
        await page.InvokeAsync(answered.SetResult);

        Assert.Equal(("selectRegionIfPresent", "region-1"), (bridge.Calls[^1], bridge.Arguments[^1][0]));
    }

    [Fact]
    public async Task SelectedRegionId_ShouldNotBeSent_WhenApplicationTakesItBackBeforeRegionsAreAnswered()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var viewer = Render<TbPdfViewer>(parameters => parameters.Add(component => component.Regions, ManyRegions(0)));
        var answered = new TaskCompletionSource();
        bridge.Held = ("applyRegions", answered.Task);

        viewer.Render(parameters => parameters
            .Add(component => component.Regions, ManyRegions(1))
            .Add(component => component.SelectedRegionId, "region-0"));
        viewer.Render(parameters => parameters
            .Add(component => component.Regions, ManyRegions(1))
            .Add(component => component.SelectedRegionId, (string?)null));
        await viewer.InvokeAsync(answered.SetResult);

        Assert.Equal(["applyRegions"], bridge.Calls);
    }

    [Fact]
    public async Task SelectedRegionId_ShouldBeSentForNewDocument_WhenOpeningClearsBoundValueFirst()
    {
        var bridge = new RecordingBridge();
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var page = Render<SelectingPage>();
        var viewer = page.FindComponent<TbPdfViewer>().Instance;
        var answered = new TaskCompletionSource();
        bridge.Held = ("open", answered.Task);

        await page.InvokeAsync(() =>
        {
            page.Instance.Source = "/b.pdf";
            page.Instance.Refresh();
        });
        // Opening clears the selection in the browser, which reports that before it answers the call.
        await page.InvokeAsync(() => viewer.HandleChangesAsync(NothingSelected));
        await page.InvokeAsync(answered.SetResult);

        Assert.Equal(["open", "applyRegions", "selectRegionIfPresent"], bridge.Calls.TakeLast(3));
        Assert.Equal("region-0", bridge.Arguments[^1][0]);
    }

    [Fact]
    public void SelectedRegionIdChanged_ShouldReceiveNull_WhenViewerHasNoRegionForSelectedId()
    {
        var bridge = new RecordingBridge { HasSelectedRegion = false };
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var received = new List<string?>();

        Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionId, "gone")
            .Add(component => component.SelectedRegionIdChanged, received.Add));

        Assert.Equal(new string?[] { null }, received);
    }

    [Fact]
    public async Task SelectedRegionIdChanged_ShouldKeepNewerSelection_WhenAnswerForMissingRegionArrivesAfterIt()
    {
        var answered = new TaskCompletionSource();
        var bridge = new RecordingBridge { HasSelectedRegion = false, Held = ("selectRegionIfPresent", answered.Task) };
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var received = new List<string?>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionId, "gone")
            .Add(component => component.SelectedRegionIdChanged, received.Add));

        await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(UserSelected(1, "a")));
        await viewer.InvokeAsync(answered.SetResult);

        Assert.Equal(["a"], received);
    }

    [Fact]
    public async Task SelectedRegionIdChanged_ShouldNotBeRaised_WhenAnAppSelectionIsReportedWhileANewerOneIsOnItsWay()
    {
        var answered = new TaskCompletionSource();
        var bridge = new RecordingBridge { Held = ("selectRegionIfPresent", answered.Task), SelectionSequence = 2 };
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var received = new List<string?>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionId, "a")
            .Add(component => component.SelectedRegionIdChanged, received.Add));

        viewer.Render(parameters => parameters.Add(component => component.SelectedRegionId, null));
        await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(
            new ChangesNotification(1, null, new SelectionState(ChangeOrigin.Api, "a", 1))));
        await viewer.InvokeAsync(answered.SetResult);

        Assert.Empty(received);
    }

    [Fact]
    public async Task SelectedRegionIdChanged_ShouldReceiveNull_WhenTheBrowserReportsAMissingRegionBeforeAnswering()
    {
        var answered = new TaskCompletionSource();
        var bridge = new RecordingBridge { HasSelectedRegion = false };
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var received = new List<string?>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionIdChanged, received.Add));
        await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(UserSelected(1, "a")));
        bridge.Held = ("selectRegionIfPresent", answered.Task);

        viewer.Render(parameters => parameters.Add(component => component.SelectedRegionId, "gone"));
        await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(
            new ChangesNotification(2, null, new SelectionState(ChangeOrigin.Api, null, 0))));
        await viewer.InvokeAsync(answered.SetResult);

        Assert.Equal(["a", null], received);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SelectedRegionIdChanged_ShouldNotReceiveNull_WhenAMissingRegionIsAnsweredWhileANewerValueWaits(
        bool somethingWasSelected)
    {
        var selectAnswered = new TaskCompletionSource();
        var regionsAnswered = new TaskCompletionSource();
        var bridge = new RecordingBridge { HasSelectedRegion = false, SelectionSequence = 2 };
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var received = new List<string?>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionIdChanged, received.Add));
        if (somethingWasSelected)
        {
            await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(UserSelected(1, "a")));
        }
        bridge.Held = ("selectRegionIfPresent", selectAnswered.Task);
        bridge.AlsoHeld = ("applyRegions", regionsAnswered.Task);

        viewer.Render(parameters => parameters.Add(component => component.SelectedRegionId, "gone"));
        if (somethingWasSelected)
        {
            await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(
                new ChangesNotification(2, null, new SelectionState(ChangeOrigin.Api, null, 0))));
        }
        viewer.Render(parameters => parameters
            .Add(component => component.Regions, ManyRegions(1))
            .Add(component => component.SelectedRegionId, "region-0"));
        await viewer.InvokeAsync(selectAnswered.SetResult);
        bridge.HasSelectedRegion = true;
        await viewer.InvokeAsync(regionsAnswered.SetResult);

        Assert.DoesNotContain(null, received);
        Assert.Equal("region-0", bridge.Arguments[^1][0]);
    }

    [Fact]
    public async Task SelectedRegionIdChanged_ShouldNotBeRaised_WhenAnAppSelectionIsReportedWhileANewerOneWaits()
    {
        var answered = new TaskCompletionSource();
        var bridge = new RecordingBridge { Held = ("applyRegions", answered.Task) };
        Services.AddSingleton<IJSRuntime>(new StubRuntime(Task.FromResult<IJSObjectReference>(bridge)));
        var received = new List<string?>();
        var viewer = Render<TbPdfViewer>(parameters => parameters
            .Add(component => component.SelectedRegionId, "a")
            .Add(component => component.SelectedRegionIdChanged, received.Add));

        viewer.Render(parameters => parameters
            .Add(component => component.Regions, ManyRegions(1))
            .Add(component => component.SelectedRegionId, null));
        await viewer.InvokeAsync(() => viewer.Instance.HandleChangesAsync(
            new ChangesNotification(1, null, new SelectionState(ChangeOrigin.Api, "a", 1))));
        await viewer.InvokeAsync(answered.SetResult);

        Assert.DoesNotContain("a", received);
    }

    [Fact]
    public async Task SelectedRegionIdChanged_ShouldReceiveSelectedId_WhenBridgeNotifies()
    {
        var received = new List<string?>();
        var viewer = Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.SelectedRegionIdChanged, received.Add));

        await viewer.InvokeAsync(() => Notifications.NotifyChanges(UserSelected(1, "a")));
        await viewer.InvokeAsync(() => Notifications.NotifyChanges(UserSelected(2, null)));

        Assert.Equal(["a", null], received);
    }

    [Fact]
    public void TbPdfViewer_ShouldSubscribeToSelection_WhenSelectedRegionIdIsBound()
    {
        Render<TbPdfViewer>(parameters =>
            parameters.Add(component => component.SelectedRegionIdChanged, (string? _) => { }));

        Assert.Equal(new ViewerSubscriptions(false, Selection: true, false, false, false, Password: true), AttachArgument(3));
    }
}
