using System.Diagnostics.Metrics;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// An app that binds no failure callback still has to hear of a load or a search that failed.
public class LoadFailureTests : BunitContext
{
    private readonly FakeLogCollector _logs = new();
    private readonly MetricCollector<long> _failed;

    public LoadFailureTests()
    {
        Services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Debug)
            .AddProvider(new FakeLoggerProvider(_logs)));
        this.AddTrailblazor();
        // The real one, whose script a test can have fail.
        Services.AddScoped<IBrowserService, BrowserService>();
        JSInterop.SetupModule("./_content/Trailblazor/mention-input.js")
            .SetupModule("createMentionInput", _ => true).SetupVoid("dispose", _ => true).SetVoidResult();
        _failed = new(Services.GetRequiredService<IMeterFactory>(), "Trailblazor", "trailblazor.control.failed");
    }

    [Fact]
    public void Grid_ShouldLogAWarningAndCountTheFailure_WhenItsProviderThrows()
    {
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trail-grid").Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.DataProvider, (_, _) => Task.FromException<GridResult<string>>(new IOException("Down"))));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")));
        AssertFailed("Trailblazor.TbDataGrid", "TbDataGrid trail-grid failed to load.", "trail-grid", "load");
    }

    [Fact]
    public async Task Grid_ShouldCountAFailedExportAndRaiseOnLoadFailed_WhenItsProviderThrowsDuringAnExport()
    {
        var loads = 0;
        var failed = new List<Exception>();
        var host = Render<AnnouncerHost>();
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trail-grid").Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.Exportable, true).Add(grid => grid.OnLoadFailed, (Exception error) => failed.Add(error))
            .Add(grid => grid.DataProvider, (_, _) => ++loads == 1
                ? Task.FromResult(new GridResult<string>(["Pine Hollow"], 1))
                : Task.FromException<GridResult<string>>(new IOException("Down"))));

        await cut.Tb().Menu("Export").ChooseAsync("CSV");

        AssertFailed("Trailblazor.TbDataGrid", "TbDataGrid trail-grid failed to export.", "trail-grid", "export");
        Assert.Equal("Down", Assert.Single(failed).Message);
        host.WaitForAssertion(() => Assert.Contains("Couldn't export the rows.", Spoken(host)));
    }

    [Fact]
    public async Task Grid_ShouldCountAFailedExportButNoFailedLoad_WhenAColumnThrowsWhileTheFileIsBuilt()
    {
        var failed = new List<Exception>();
        var host = Render<AnnouncerHost>();
        var trip = new Trip();
        var cut = Render<TbDataGrid<Trip>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trips")
            .Add(grid => grid.TelemetryName, "trip-grid")
            .Add(grid => grid.DataProvider, (_, _) => Task.FromResult(new GridResult<Trip>([trip], 1)))
            .Add(grid => grid.Exportable, true).Add(grid => grid.OnLoadFailed, (Exception error) => failed.Add(error))
            .Add(grid => grid.Labels, new DataGridLabels { ExportFailed = "The trips didn't export." })
            .AddChildContent<TbColumn<Trip, object?>>(column => column.Add(name => name.Field, trip => trip.Name)));
        trip.Broken = true;

        await cut.Tb().Menu("Export").ChooseAsync("CSV");

        AssertFailed("Trailblazor.TbDataGrid", "TbDataGrid trip-grid failed to export.", "trip-grid", "export");
        Assert.Empty(failed);
        host.WaitForAssertion(() => Assert.Contains("The trips didn't export.", Spoken(host)));
        Assert.DoesNotContain("Couldn't load the rows.", Spoken(host));
    }

    [Fact]
    public async Task Grid_ShouldCountAFailedExport_WhenTheFileDoesNotDownload()
    {
        var host = Render<AnnouncerHost>();

        var (download, choosing) = ExportTrails();
        download.SetException(new JSException("Down"));
        await choosing;

        AssertFailed("Trailblazor.TbDataGrid", "TbDataGrid trail-grid failed to export.", "trail-grid", "export");
        host.WaitForAssertion(() => Assert.Contains("Couldn't export the rows.", Spoken(host)));
    }

    [Fact]
    public async Task Grid_ShouldStillCountAFailedExport_WhenTheUserLeavesThePageDuringTheDownload()
    {
        var (download, choosing) = ExportTrails();
        await DisposeComponentsAsync();
        download.SetException(new JSException("Down"));
        await choosing;

        AssertFailed("Trailblazor.TbDataGrid", "TbDataGrid trail-grid failed to export.", "trail-grid", "export");
    }

    [Fact]
    public async Task Grid_ShouldCountNoFailedExport_WhenTheCircuitGoesAwayDuringTheDownload()
    {
        var (download, choosing) = ExportTrails();
        download.SetException(new JSDisconnectedException("Gone"));
        await choosing;

        Assert.Empty(_failed.GetMeasurementSnapshot());
    }

    // Exports a grid from its menu, and returns its download, still under way, and the click.
    private (JSRuntimeInvocationHandler Download, Task Choosing) ExportTrails()
    {
        var download = JSInterop.SetupModule("./_content/Trailblazor/browser.js").SetupVoid("download", _ => true);
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trail-grid").Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.Exportable, true).Add(grid => grid.Items, ["Pine Hollow"]));
        return (download, cut.Tb().Menu("Export").ChooseAsync("CSV"));
    }

    [Fact]
    public void Scheduler_ShouldLogAWarningAndCountTheFailure_WhenItsProviderThrows()
    {
        var cut = Render<TbScheduler<Trip>>(parameters => parameters.Add(scheduler => scheduler.AriaLabel, "Bookings")
            .Add(scheduler => scheduler.TelemetryName, "bookings").Add(scheduler => scheduler.ItemText, trip => "Trip")
            .Add(scheduler => scheduler.ItemStart, _ => DateTimeOffset.UtcNow)
            .Add(scheduler => scheduler.ItemEnd, _ => DateTimeOffset.UtcNow)
            .Add(scheduler => scheduler.DataProvider, (_, _) => throw new IOException("Down")));

        cut.WaitForElement("[data-part=failed]");
        AssertFailed("Trailblazor.TbScheduler", "TbScheduler bookings failed to load.", "bookings", "load");
    }

    [Fact]
    public void VirtualList_ShouldLogAWarningAndCountTheFailure_WhenItsProviderThrows()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = Render<TbVirtualList<string>>(parameters => parameters.Add(list => list.AriaLabel, "Trails")
            .Add(list => list.TelemetryName, "trail-list")
            .Add(list => list.PageProvider, _ => throw new IOException("Down")));

        cut.WaitForElement("[data-part=failed]");
        AssertFailed("Trailblazor.TbVirtualList", "TbVirtualList trail-list failed to load.", "trail-list", "load");
    }

    [Fact]
    public void Tree_ShouldLogAWarningAndCountTheFailure_WhenLoadingChildrenThrows()
    {
        var cut = Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.TelemetryName, "place-tree").Add(tree => tree.Items, ["North"])
            .Add(tree => tree.HasChildren, _ => true)
            .Add(tree => tree.LoadChildren, (_, _) => Task.FromException<IEnumerable<string>>(new IOException("Down"))));

        cut.Find("[role=treeitem] [data-part=toggle]").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")));
        AssertFailed("Trailblazor.TbTreeView", "TbTreeView place-tree failed to load.", "place-tree", "load");
    }

    [Fact]
    public async Task TreeSelect_ShouldLogAWarningAndCountTheFailureUnderItsName_WhenLoadingChildrenThrows()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        using var telemetry = this.CollectTelemetry();
        var cut = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(field => field.Label, "Place")
            .Add(field => field.TelemetryName, "place-picker").Add(field => field.Items, ["North"])
            .Add(field => field.ItemText, item => item).Add(field => field.HasChildren, _ => true)
            .Add(field => field.LoadChildren, (_, _) => Task.FromException<IEnumerable<string>>(new IOException("Down"))));

        await cut.Tb().TreeSelect("Place").OpenAsync();
        cut.Find("[role=treeitem] [data-part=toggle]").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")));
        AssertFailed("Trailblazor.TbTreeSelect", "TbTreeSelect place-picker failed to load.", "place-picker", "load");
        var span = Assert.Single(telemetry.Spans("place-picker"));
        Assert.Equal(("TbTreeSelect load", "failed"),
            (span.OperationName, (string?)span.GetTagItem("trailblazor.outcome")));
    }

    [Fact]
    public async Task TreeSelect_ShouldTellTheApp_WhenLoadingChildrenThrows()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var failures = new List<Exception>();
        var cut = Render<TbTreeSelect<string, string>>(parameters => parameters.Add(field => field.Label, "Place")
            .Add(field => field.Items, ["North"]).Add(field => field.ItemText, item => item)
            .Add(field => field.HasChildren, _ => true).Add(field => field.OnLoadFailed, failures.Add)
            .Add(field => field.LoadChildren, (_, _) => Task.FromException<IEnumerable<string>>(new IOException("Down"))));

        await cut.Tb().TreeSelect("Place").OpenAsync();
        cut.Find("[role=treeitem] [data-part=toggle]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Down", Assert.Single(failures).Message));
    }

    [Fact]
    public async Task Autocomplete_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows()
    {
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.TelemetryName, "trail-search").Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) => Task.FromException<IEnumerable<string>>(new IOException("Down"))));

        await cut.InvokeAsync(() => cut.Find("input").Input("pi"));

        cut.WaitForAssertion(() => Assert.Single(_logs.GetSnapshot(), log => log.Level == LogLevel.Warning));
        AssertFailed("Trailblazor.TbAutocomplete", "TbAutocomplete trail-search failed to search.", "trail-search",
            "search");
    }

    [Fact]
    public async Task TagInput_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows()
    {
        JSInterop.SetupModule("./_content/Trailblazor/tag-input.js")
            .SetupModule("createTagInput", _ => true).SetupVoid("dispose", _ => true).SetVoidResult();
        var cut = Render<TbTagInput>(parameters => parameters.Add(field => field.Label, "Features")
            .Add(field => field.TelemetryName, "feature-tags").Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) => Task.FromException<IEnumerable<string>>(new IOException("Down"))));

        await cut.Tb().TagInput("Features").SearchAsync("sh");

        AssertFailed("Trailblazor.TbTagInput", "TbTagInput feature-tags failed to search.", "feature-tags", "search");
    }

    [Fact]
    public async Task CommandPalette_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows()
    {
        var cut = Render<TbCommandPalette<string>>(parameters => parameters.Add(palette => palette.Items, [])
            .Add(palette => palette.Open, true).Add(palette => palette.TelemetryName, "app-commands")
            .Add(palette => palette.DebounceDelay, TimeSpan.Zero)
            .Add(palette => palette.Search, (_, _) => throw new IOException("Down")));

        await cut.Tb().CommandPalette().SearchAsync("1042");

        AssertFailed("Trailblazor.TbCommandPalette", "TbCommandPalette app-commands failed to search.", "app-commands",
            "search");
    }

    [Fact]
    public async Task MentionInput_ShouldLogAWarningAndCountTheFailure_WhenItsSearchThrows()
    {
        var cut = Render<TbMentionInput>(parameters => parameters.Add(field => field.Label, "Comment")
            .Add(field => field.TelemetryName, "comment-box")
            .Add(field => field.Search, (_, _) => throw new IOException("Down")));

        await cut.Tb().MentionInput("Comment").TypeAsync("@a");

        AssertFailed("Trailblazor.TbMentionInput", "TbMentionInput comment-box failed to search.", "comment-box",
            "search");
    }

    [Fact]
    public async Task RichTextEditor_ShouldLogAWarningAndCountTheFailure_WhenItsMentionSearchThrows()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/rich-text-editor.js")
            .SetupModule("attachRichTextEditor", _ => true);
        foreach (var call in new[] { "setValue", "setOptions", "setMentions", "dispose" })
        {
            handle.SetupVoid(call, _ => true).SetVoidResult();
        }

        var cut = Render<TbRichTextEditor>(parameters => parameters.Add(editor => editor.Label, "Report")
            .Add(editor => editor.TelemetryName, "trail-report").Add(editor => editor.MentionTriggers, "@")
            .Add(editor => editor.MentionSearch, (_, _) => throw new IOException("Down")));
        var handed = handle.Invocations["setMentions"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => ((DotNetObjectReference<MentionInputEvents>)handed).Value.OnQuery("@", "a", 1));

        AssertFailed("Trailblazor.TbRichTextEditor", "TbRichTextEditor trail-report failed to search.", "trail-report",
            "search");
    }

    [Fact]
    public async Task FileUpload_ShouldLogAWarningAndCountTheFailure_WhenItsUploadThrows()
    {
        var cut = Render<TbFileUpload>(parameters => parameters.Add(field => field.Label, "Photos")
            .Add(field => field.TelemetryName, "trail-photos")
            .Add(field => field.Upload, (_, _, _) => throw new IOException("Down")));
        var photos = cut.Tb().FileUpload("Photos");

        await photos.ChooseAsync(InputFileContent.CreateFromText("x", "ridge.pdf", contentType: "application/pdf"));
        await photos.WaitForUploadsAsync();

        AssertFailed("Trailblazor.TbFileUpload", "TbFileUpload trail-photos failed to upload.", "trail-photos",
            "upload");
    }

    [Fact]
    public void Grid_ShouldLogUnderItsLabelAndCountNothing_WhenItHasNoTelemetryName()
    {
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.DataProvider, (_, _) => Task.FromException<GridResult<string>>(new IOException("Down"))));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")));
        Assert.Equal("TbDataGrid Trails failed to load.", Assert.Single(Warnings()).Message);
        Assert.Empty(_failed.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task Autocomplete_ShouldLogAndCountNothing_WhenAnEarlierSearchFailsAfterTheUserTypedAgain()
    {
        var first = new TaskCompletionSource<IEnumerable<string>>();
        var calls = 0;
        var cut = Render<TbAutocomplete<string>>(parameters => parameters.Add(field => field.Label, "Trail")
            .Add(field => field.TelemetryName, "trail-search").Add(field => field.DebounceDelay, TimeSpan.Zero)
            .Add(field => field.Search, (_, _) => ++calls == 1 ? first.Task
                : Task.FromResult<IEnumerable<string>>(["Pine Hollow"])));
        var typed = cut.InvokeAsync(() => cut.Find("input").Input("pi"));
        await cut.InvokeAsync(() => cut.Find("input").Input("pin"));

        await cut.InvokeAsync(() => first.SetException(new IOException("Down")));
        await typed;

        Assert.Empty(Warnings());
        Assert.Empty(_failed.GetMeasurementSnapshot());
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldThrowTheProvidersOwnException_WhenTheProviderFails()
    {
        var loads = 0;
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.ChildContent, NameColumn())
            .Add(grid => grid.DataProvider, (_, _) => ++loads == 1
                ? Task.FromResult(new GridResult<string>(["Pine Hollow"], 1))
                : Task.FromException<GridResult<string>>(new IOException("Down"))));

        var thrown = await Assert.ThrowsAsync<IOException>(() => cut.InvokeAsync(() => cut.Instance.ExportCsvAsync()));

        Assert.Equal("Down", thrown.Message);
    }

    [Fact]
    public void Tree_ShouldLogAKeyByItsType_WhenTheItemIsItsOwnKey()
    {
        var place = new Place { Name = "North" };
        var cut = Render<TbTreeView<Place, Place>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.Items, [place]));
        // A record's equality and hash code follow its values, so the row no longer finds it.
        place.Name = "South";

        cut.Find("[role=treeitem]").Click();

        var log = Assert.Single(_logs.GetSnapshot(), log => log.Category == "Trailblazor.TbTreeView");
        Assert.Equal("The tree Places dropped an event for the key of type Place, which no row has anymore.",
            log.Message);
    }

    [Fact]
    public void Tree_ShouldLogAtDebug_WhenAClickedRowsKeyFindsNoRowNow()
    {
        var key = new Shifty();
        var cut = Render<TbTreeView<string, Shifty>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.Items, ["North"]).Add(tree => tree.KeySelector, _ => key));
        key.Hash = 1;

        cut.Find("[role=treeitem]").Click();

        var log = Assert.Single(_logs.GetSnapshot(), log => log.Category == "Trailblazor.TbTreeView");
        Assert.Equal(LogLevel.Debug, log.Level);
        Assert.Equal("The tree Places dropped an event for the key Shifty, which no row has anymore.", log.Message);
    }

    // A key whose hash code changes no longer finds its row.
    private sealed class Shifty
    {
        public int Hash { get; set; }

        public override int GetHashCode() => Hash;

        public override string ToString() => nameof(Shifty);
    }

    private static IReadOnlyList<string> Spoken(IRenderedComponent<AnnouncerHost> host) =>
        [.. host.FindAll("[role=status] p").Select(p => p.TextContent)];

    private sealed record Place
    {
        public string Name { get; set; } = "";
    }

    // A trip whose name throws once it breaks, as a column's field can while a file is built.
    private sealed class Trip
    {
        public bool Broken { get; set; }

        public string Name => Broken ? throw new IOException("Down") : "Pine Hollow";
    }

    private IEnumerable<FakeLogRecord> Warnings() => _logs.GetSnapshot().Where(log => log.Level >= LogLevel.Warning);

    private void AssertFailed(string category, string message, string telemetryName, string action)
    {
        var log = Assert.Single(Warnings());
        Assert.Equal((category, LogLevel.Warning, message, "Down", new EventId(47000, "CallFailed")),
            (log.Category, log.Level, log.Message, log.Exception?.Message, log.Id));
        var counted = Assert.Single(_failed.GetMeasurementSnapshot());
        // The exception's type, never its message, which may hold the app's data.
        Assert.Equal((1L, telemetryName, action, log.Exception!.GetType().FullName),
            (counted.Value, counted.Tags["trailblazor.telemetry_name"], counted.Tags["trailblazor.action"],
                counted.Tags["error.type"]));
    }

    private static RenderFragment NameColumn() => builder =>
    {
        builder.OpenComponent<TbColumn<string, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<string, object?>.Field),
            (Expression<Func<string, object?>>)(name => name));
        builder.AddAttribute(2, nameof(TbColumn<string, object?>.Title), "Name");
        builder.CloseComponent();
    };
}
