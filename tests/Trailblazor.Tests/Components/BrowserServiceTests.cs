using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;
using Trailblazor.Primitives;

namespace Trailblazor.Tests.Components;

public class BrowserServiceTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public BrowserServiceTests()
    {
        Services.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/browser.js");
    }

    private IBrowserService Browser => Services.GetRequiredService<IBrowserService>();

    [Fact]
    public async Task ObserveBreakpoint_ShouldPassTheBreakpointsAndCallBack_WhenTheBrowserReports()
    {
        _module.SetupModule("observeBreakpoint", _ => true);
        var reported = new List<Breakpoint>();

        await Browser.ObserveBreakpointAsync(breakpoint =>
        {
            reported.Add(breakpoint);
            return Task.CompletedTask;
        });
        var arguments = _module.Invocations["observeBreakpoint"].Single().Arguments;
        await ((DotNetObjectReference<BrowserListener<Breakpoint>>)arguments[0]!).Value.OnChange(Breakpoint.Md);

        Assert.Equal([640, 768, 1024, 1280], (int[])arguments[1]!);
        Assert.Equal([Breakpoint.Md], reported);
    }

    [Fact]
    public async Task Dialogs_ShouldGiveTheAppWhatTheUserChose_WhenTheUserTakesLongerThanBlazorServersLimit()
    {
        using var service = ServiceOver(new ServerRuntime());
        IBrowserService browser = service;
        using var file = new MemoryStream([1]);

        await using var folder = await browser.PickFolderAsync();
        await folder!.SaveAsync(file, "pine-hollow.gpx");
        var saved = await browser.SaveAsync(file, "pine-hollow.gpx");
        var color = await browser.PickColorAsync();
        await browser.DownloadAsync(file, "pine-hollow.gpx");

        Assert.Equal(("Trails", true, "#336699"), (folder.Name, saved, color));
    }

    [Fact]
    public async Task PickColorAsync_ShouldEnd_WhenTheCircuitGoesAwayWhileTheUserPicks()
    {
        var service = ServiceOver(new ServerRuntime { Answers = false });

        var picking = service.PickColorAsync();
        service.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => picking);
    }

    [Fact]
    public async Task DownloadAsync_ShouldFail_WhenTheBrowserStopsReadingTheFile()
    {
        var time = new FakeTimeProvider();
        using var service = ServiceOver(new ServerRuntime { Answers = false }, time);
        using var file = new MemoryStream(new byte[10]);

        var download = service.DownloadAsync(file, "pine-hollow.gpx");
        while (file.ReadByte() >= 0)
        {
            await PassAMinuteAsync();
            Assert.False(download.IsCompleted);
        }

        await PassAMinuteAsync();
        await PassAMinuteAsync();
        await Assert.ThrowsAsync<TimeoutException>(() => download);

        async Task PassAMinuteAsync()
        {
            time.Advance(TimeSpan.FromMinutes(1));
            await Task.Delay(20, Xunit.TestContext.Current.CancellationToken);
        }
    }

    private static BrowserService ServiceOver(JSRuntime runtime, TimeProvider? time = null) =>
        new(new JsModuleLoader(runtime), time ?? TimeProvider.System);

    // Cancels calls as Blazor Server does, after a far shorter time, and answers what waits for a user later than that,
    // or never.
    private sealed class ServerRuntime : JSRuntime
    {
        public bool Answers { get; init; } = true;

        protected override async void BeginInvokeJS(long taskId, string identifier, string? argsJson,
            JSCallResultType resultType, long targetInstanceId)
        {
            var (answer, waits) = identifier switch
            {
                "import" => ("""{"__jsObjectId":1}""", false),
                "pickFolder" => ("""{"__jsObjectId":2}""", true),
                "getName" => ("\"Trails\"", false),
                "save" => (targetInstanceId == 1 ? "true" : "null", true),
                "pickColor" => ("\"#336699\"", true),
                _ => ("null", identifier == "download"),
            };
            // Only now, so the first call may take its time.
            DefaultAsyncTimeout = TimeSpan.FromMilliseconds(50);
            if (waits)
            {
                await Task.Delay(Answers ? 250 : Timeout.Infinite);
            }

            DotNetDispatcher.EndInvokeJS(this, $"[{taskId},true,{answer}]");
        }

        protected override void EndInvokeDotNet(DotNetInvocationInfo invocationInfo,
            in DotNetInvocationResult invocationResult)
        {
        }

        protected override Task TransmitStreamAsync(long streamId, DotNetStreamReference dotNetStreamReference) =>
            Task.CompletedTask;
    }

    [Fact]
    public async Task ObserveMediaQuery_ShouldPassTheQueryAndCallBack_WhenTheBrowserReports()
    {
        _module.SetupModule("observeMediaQuery", _ => true);
        var reported = new List<bool>();

        await Browser.ObserveMediaQueryAsync("(hover: none)", matches =>
        {
            reported.Add(matches);
            return Task.CompletedTask;
        });
        var arguments = _module.Invocations["observeMediaQuery"].Single().Arguments;
        await ((DotNetObjectReference<BrowserListener<bool>>)arguments[0]!).Value.OnChange(true);

        Assert.Equal("(hover: none)", arguments[1]);
        Assert.Equal([true], reported);
    }

    [Fact]
    public async Task ObserveViewport_ShouldLogTheFailureAndNotThrow_WhenTheAppsCallbackThrows()
    {
        var logs = new FakeLogCollector();
        Services.AddSingleton<ILogger<BrowserService>>(new FakeLogger<BrowserService>(logs));
        _module.SetupModule("observeViewport", _ => true);

        await Browser.ObserveViewportAsync(_ => throw new InvalidOperationException("Offline."));
        var listener = (DotNetObjectReference<BrowserListener<Viewport>>)
            _module.Invocations["observeViewport"].Single().Arguments[0]!;
        await listener.Value.OnChange(new Viewport(800, 600));

        var log = Assert.Single(logs.GetSnapshot());
        Assert.Equal((LogLevel.Error, "Offline."), (log.Level, log.Exception?.Message));
    }

    [Fact]
    public async Task Dispose_ShouldStopTheBrowserOnce_WhenCalledTwice()
    {
        var handle = _module.SetupModule("observeViewport", _ => true);
        handle.SetupVoid("dispose").SetVoidResult();
        var observation = await Browser.ObserveViewportAsync(_ => Task.CompletedTask);

        await observation.DisposeAsync();
        await observation.DisposeAsync();

        Assert.Single(handle.Invocations["dispose"]);
    }
}
